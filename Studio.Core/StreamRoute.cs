namespace Studio.Core;

/// <summary>What the desk asks of the sender of one destination. RtmpStream is the real one. A check uses one without a process.</summary>
internal interface IStreamSender:IDisposable{
 /// <summary>True once the encoder reports progress. It does so only after its destination has accepted the stream. False if it ended before.</summary>
 Task<bool> Connected{get;}
 int Frames{get;}
 int EncodedFrames{get;}
 /// <summary>Pictures it would take now without refusing one.</summary>
 int Room{get;}
 bool Running{get;}
 string Status{get;}
 CaptureWatch ArmSafety(bool greenKey);
 void AddCapturedFrame(byte[] video,byte[] pcm,byte[]? appOnly);
 Task FinishAsync();
 void Abort();
}

/// <summary>
/// One destination of the running stream, with everything that is its own: encoder, queue, writer, guard, sound position, result.
/// Only the drawn picture is shared with another destination, so the loss of one cannot reach the other.
/// </summary>
internal sealed class StreamRoute(StreamDestination to){
 internal const string NoAnswer="The destination did not answer. Check the address, the key and the network.";
 StreamDestination? to=to;
 // Stays after Forget, so that a second encoder is never pointed at the place this one is sending to. It cannot be turned back into the address.
 readonly int mark=Mark(to);
 static int Mark(StreamDestination to)=>to.Address.GetHashCode(StringComparison.Ordinal);
 internal bool SameAddress(StreamDestination other)=>mark==Mark(other);
 internal string Name{get;}=to.Name;
 internal string Host{get;}=HostOf(to);
 internal bool Srt{get;}=HostOf(to).StartsWith("srt:",StringComparison.Ordinal);
 /// <summary>Null once it was forgotten. Then it cannot be started again from here.</summary>
 internal StreamDestination? To=>to;
 internal IStreamSender? Sender;
 internal CaptureWatch? Watch;
 internal CaptureReceipt? Last;
 internal CaptureStop? Stop;
 internal PcmFanout.Feed? App,Input;
 /// <summary>How loud the sound is that it really gets. Null before its clock runs, after its end, and for a stream without sound.</summary>
 internal SoundLevel? Level;
 internal bool Connecting,Ending,Stopped;
 /// <summary>A slide started it. Taking that permission back also ends it as long as it is still connecting.</summary>
 internal bool FromSlide;
 /// <summary>Why it never began. A message of ours, never one of the encoder: that could hold the key.</summary>
 internal string? Problem;
 internal int Sent;
 internal Task<bool> Finalize=Task.FromResult(false);

 static string HostOf(StreamDestination to){try{return StreamEndpoint.HostLabel(to.Uri);}catch(InvalidDataException){return "";}}
 internal void Forget()=>to=null;
 /// <summary>Its clock runs and it takes pictures.</summary>
 internal bool Live=>Sender!=null&&Watch!=null;
 internal bool Busy=>Sender!=null||Connecting||Ending;
 internal bool Interrupted=>Lost(Watch,Last,Stop);
 internal bool Failed=>Problem!=null||Interrupted;
 /// <summary>Live, and its guard has not given it up.</summary>
 internal bool Sending=>Live&&!Interrupted;
 internal StreamState State=>
  Interrupted?StreamState.Interrupted:Problem!=null?StreamState.Refused:
  Live?StreamState.Sending:Ending?StreamState.Finishing:Connecting||Sender!=null?StreamState.Connecting:
  Last!=null?StreamState.Ended:Stopped?StreamState.Stopped:StreamState.Waiting;
 internal static bool Lost(CaptureWatch? active,CaptureReceipt? last,CaptureStop? stop)=>
  (active?.Lost??(last is {Loss:not CaptureLoss.None}))||stop is {End:not CaptureEnd.Complete};
 /// <summary>Copies the receipt, never the writer, its queue or its address.</summary>
 internal void KeepResult(){
  if(Watch==null)return;
  Last=Watch.Receipt;Watch=null;
 }
 internal void DropSound(){App?.Dispose();Input?.Dispose();App=Input=null;Level=null;}
}
