namespace Studio.Core;

// Session-local evidence only. A completed write is not an encoder or receiver acknowledgement.
[Flags]
internal enum CaptureIntent { Program=0, AudienceBlack=1, InputMuted=2 }
internal enum CaptureLoss { None, Late, Unconfirmed, QueueFull, Source, Writer, Aborted }
internal readonly record struct CaptureCommand(long Session,long Sequence);
internal readonly record struct CaptureReceipt(
    CaptureCommand Command,CaptureIntent Intent,long RequestedAt,
    long AcceptedSequence,long AcceptedAt,long WrittenSequence,long WrittenAt,
    int Accepted,int Written,CaptureLoss Loss,int NeutralPairs,long FirstNeutralAt,
    bool CutRequested,bool Closed) {
    internal bool Wrote(CaptureCommand expected)=>
        expected.Session>0&&expected.Sequence>0&&Loss==CaptureLoss.None&&
        Command==expected&&WrittenSequence==expected.Sequence;
}

// One producer and one FIFO writer per session. No render, mix, dispatcher,
// pipe, process or file operation while holding the admission lock.
internal sealed class CaptureWatch {
    internal const int MaxDue=4;
    internal const int TailPairs=4;
    internal const int StreamStopMs=750;
    // Combined existing writer and process wait budgets, measured even
    // when the normal async finalizer cannot run its continuation.
    internal const int StreamDrainMs=16000,RecordingDrainMs=40000;
    static long nextSession;
    readonly long session=Interlocked.Increment(ref nextSession);
    readonly object gate=new();
    readonly int fps;
    readonly long start;
    readonly TimeProvider time;
    readonly Action closeInput;
    readonly Func<bool>? exited;
    readonly Action? forceStop;
    readonly byte[]? black,silence,blank;
    long sequence=1,requested,finishRequested,acceptedSequence,acceptedAt,writtenSequence,writtenAt,firstNeutral;
    int accepted,written,firstForCommand=1,neutral,blackThrough,muteThrough;
    bool closing,cut,closed,sealedInput,tailClaimed;
    CaptureLoss loss;
    CaptureIntent intent;
    CaptureCommand sampled;

    // Armed after the worker exists, before the first
    // tick. Only a stream gets private, zero-initialized emergency buffers.
    internal CaptureWatch(int fps,Action closeInput,Func<bool>? exited=null,
                          Action? forceStop=null,StreamSettings? live=null,TimeProvider? time=null,bool greenKey=false,long? started=null,int opened=0) {
        if(fps is <1 or >60)throw new ArgumentOutOfRangeException(nameof(fps));
        // The picture that opened a stream's connection was accepted and written before this clock. It counts, so what is due stays what is handed over.
        if(opened is <0 or >1||opened>0&&live==null)throw new ArgumentOutOfRangeException(nameof(opened));
        accepted=written=opened;
        if((exited==null)!=(forceStop==null))throw new ArgumentException("Incomplete encoder stop path");
        if(live!=null){
            if(!live.Valid||live.Fps!=fps||forceStop==null)throw new ArgumentException("Invalid stream guard");
            black=new byte[live.FrameBytes];silence=new byte[live.PcmBytes];
            // Ordinary F8 clears a chroma-key overlay to its key color.
            // Emergency shutdown always writes true black on every route.
            blank=black;
            if(greenKey){
                blank=new byte[live.FrameBytes];
                for(int i=1;i<blank.Length;i+=3)blank[i]=255;
            }
        }
        this.fps=fps;this.closeInput=closeInput;this.exited=exited;this.forceStop=forceStop;
        this.time=time??TimeProvider.System;
        // A recording and a stream asked for together count from one time, each with its own guard. Never from a time still to come.
        long now=this.time.GetTimestamp();start=requested=started is long at&&at<now?at:now;
    }
    internal void Start(){
        new Thread(Run){IsBackground=true,Name=black==null?"PaxCue recording deadline":"PaxCue stream deadline"}.Start();
    }

    CaptureCommand Command=>new(session,sequence);
    internal CaptureReceipt Receipt {
        get {lock(gate)return new(Command,intent,requested,acceptedSequence,acceptedAt,
            writtenSequence,writtenAt,accepted,written,loss,neutral,firstNeutral,cut,closed);}
    }
    internal bool Lost {get{lock(gate){Check(time.GetTimestamp());return loss!=CaptureLoss.None;}}}
    internal bool Open {get{lock(gate)return !closing&&loss==CaptureLoss.None;}}
    // For one stop time shared by several routes. Reading it changes no limit.
    internal long Started=>start;
    internal int Due {
        get {
            var due=(Int128)(time.GetTimestamp()-start)*fps/time.TimestampFrequency;
            return due>=int.MaxValue?int.MaxValue:(int)due;
        }
    }

    void Trip(CaptureLoss reason,long now) {
        if(loss!=CaptureLoss.None||closed)return;
        loss=reason;sequence++;requested=now;
        Monitor.PulseAll(gate);
    }
    bool PendingLiveWrite=>black!=null&&intent!=CaptureIntent.Program&&writtenSequence!=sequence;
    bool Overdue(long elapsed,long slots)=>(Int128)elapsed*fps>=(Int128)slots*time.TimestampFrequency;
    void Check(long now) {
        if(closed||loss!=CaptureLoss.None)return;
        // First instant with five outstanding slots. A late producer cannot
        // renew the lease by racing a delayed watchdog wake-up.
        if(!closing&&Overdue(now-start,(long)accepted+MaxDue+1))
            Trip(CaptureLoss.Late,now);
        else if(PendingLiveWrite&&Overdue(now-requested,MaxDue+1))
            Trip(CaptureLoss.Unconfirmed,now);
    }
    internal void Fail(CaptureLoss reason) {
        if(reason==CaptureLoss.None)throw new ArgumentOutOfRangeException(nameof(reason));
        lock(gate)Trip(reason,time.GetTimestamp());
    }

    internal CaptureCommand Observe(CaptureIntent value,bool beginFrame=false) {
        lock(gate){
            long now=time.GetTimestamp();Check(now);
            if(!closing&&loss==CaptureLoss.None){
                if(value!=intent){
                    // Even immediate release cannot uncover older queued live data.
                    if(((intent|value)&CaptureIntent.AudienceBlack)!=0)blackThrough=accepted;
                    if(((intent|value)&CaptureIntent.InputMuted)!=0)muteThrough=accepted;
                    intent=value;sequence++;requested=now;firstForCommand=accepted+1;
                }
                if(beginFrame)sampled=Command;
            }
            return Command;
        }
    }
    // Only the bounded queue's nonblocking TryAdd belongs inside this callback.
    internal bool Offer(Func<bool> tryAdd) {
        lock(gate){
            long now=time.GetTimestamp();Check(now);
            if(closing||loss!=CaptureLoss.None)return false;
            if(sampled!=Command){Trip(CaptureLoss.Source,now);return false;}
            if(!tryAdd()){Trip(CaptureLoss.QueueFull,time.GetTimestamp());return false;}
            accepted++;
            if(acceptedSequence!=sequence){acceptedSequence=sequence;acceptedAt=time.GetTimestamp();}
            return true;
        }
    }

    // Linearize one live write. An in-flight write can finish after a cut.
    // Later queued program packets cannot start. A local mute preserves the
    // separately retained app mix. Audience blackout does not mute audio.
    internal bool WriteLive(byte[] video,byte[] mixed,byte[]? appOnly,Action<byte[],byte[]> write){
        if(blank==null||silence==null)throw new InvalidOperationException("No stream buffers");
        lock(gate){
            Check(time.GetTimestamp());
            if(cut||closed||loss!=CaptureLoss.None)return false;
            if(written>=accepted)throw new InvalidOperationException("Missing stream packet");
            if(written<blackThrough||(intent&CaptureIntent.AudienceBlack)!=0)video=blank;
            if(written<muteThrough||(intent&CaptureIntent.InputMuted)!=0)mixed=appOnly??silence;
        }
        write(video,mixed);
        ProgramWritten();
        return true;
    }
    internal void ProgramWritten(){
        lock(gate){
            if(written>=accepted)throw new InvalidOperationException("Out-of-order capture write");
            Check(time.GetTimestamp());written++;
            if(!cut&&loss==CaptureLoss.None&&written>=firstForCommand&&writtenSequence!=sequence){
                writtenSequence=sequence;writtenAt=time.GetTimestamp();
            }
        }
    }

    // Sole live writer, before pipe EOF. No replay, restart or fabricated
    // recording data. A partial write, timeout or abort earns no receipt.
    internal void ClosePicture(Action<byte[],byte[]> write) {
        if(black==null||silence==null)throw new InvalidOperationException("No recording tail");
        lock(gate){
            if(loss==CaptureLoss.None||cut||closed||tailClaimed)return;
            tailClaimed=true;
        }
        for(int i=0;i<TailPairs;i++){
            lock(gate){if(cut||closed||Expired())return;}
            write(black,silence);
            lock(gate){
                if(cut||closed||Expired())return;
                if(++neutral==1)firstNeutral=time.GetTimestamp();
            }
        }
    }

    internal void Finish(){
        lock(gate){
            long now=time.GetTimestamp();Check(now);
            if(intent!=CaptureIntent.Program&&acceptedSequence!=sequence)Trip(CaptureLoss.Unconfirmed,now);
            if(!closing)finishRequested=now;
            closing=true;
            Monitor.PulseAll(gate);
        }
    }
    internal void Cancel(){
        lock(gate){
            if(closed)return;
            Trip(CaptureLoss.Aborted,time.GetTimestamp());
            closing=cut=true;Monitor.PulseAll(gate);
        }
    }
    internal void Closed(){
        lock(gate){closing=closed=true;Monitor.PulseAll(gate);}
    }
    bool Expired()=>time.GetElapsedTime(requested,time.GetTimestamp()).TotalMilliseconds>=
        (black==null?20000:StreamStopMs);

    // Called on a dedicated thread. Deterministic tests advance time and
    // step this same method without sleeping or creating a child process.
    internal bool Poll(){
        bool seal;
        lock(gate){
            Check(time.GetTimestamp());
            if(cut||closed)return false;
            if(loss==CaptureLoss.None&&!closing)return true;
            seal=!sealedInput;sealedInput=true;
        }
        // Wake the consuming writer, including when WPF never returns.
        if(seal)closeInput();
        if(exited==null)return false;
        if(exited()){
            // On an ordinary stop the finalizer still has to check the
            // encoder's exit code and the file or frame counters.
            if(Lost)Closed();
            return false;
        }
        lock(gate){
            if(cut||closed)return false;
            if(loss==CaptureLoss.None){
                long now=time.GetTimestamp();
                if(time.GetElapsedTime(finishRequested,now).TotalMilliseconds<
                   (black==null?RecordingDrainMs:StreamDrainMs))return true;
                Trip(CaptureLoss.Writer,now);
            }else if(!Expired())return true;
        }
        Cut();return false;
    }
    void Run(){
        try{
            while(Poll())lock(gate){if(!cut&&!closed)Monitor.Wait(gate,10);}
        }catch{
            Fail(CaptureLoss.Writer);
            Cut();
        }
    }
    void Cut(){
        lock(gate){
            if(cut||closed)return;
            cut=true;
        }
        try{forceStop?.Invoke();}catch{ /* A requested stop remains unconfirmed. */ }
    }
}
