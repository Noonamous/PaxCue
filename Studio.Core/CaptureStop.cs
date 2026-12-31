namespace Studio.Core;

/// <summary>How the last hand-over of a normal stop went. Only Complete says that every picture due at the stop is there.</summary>
internal enum CaptureEnd{Complete,Late,NoRoom,Closed,Failed}

/// <summary>
/// A normal stop of a recording or stream. The timer hands over what became due since its last tick, so stopping only the timer loses what became due after it:
/// 329 pictures where 330 were due. This hands over exactly those, once, and says what happened.
/// One draw can cover several overdue video slots. They share that picture and each consumes its own audio block.
/// A partial submission is counted once. Never wait for room, retry a packet or fill to a target count.
/// </summary>
/// <param name="Started">When this route's clock began.</param>
/// <param name="At">The one stop time. Both are in units of Frequency.</param>
/// <param name="Due">Pictures due on this route's own clock at that time.</param>
/// <param name="Before">Pictures already handed over.</param>
/// <param name="After">Pictures handed over at the end.</param>
/// <param name="Problem">The kind of error, never its text: that may hold an address or a path.</param>
internal readonly record struct CaptureStop(long Started,long At,long Frequency,int Due,int Before,int After,CaptureEnd End,string? Problem=null){
 /// <summary>As many overdue pictures as a tick may hand over.</summary>
 internal const int Most=4;
 /// <summary>This route's clock at the stop, in seconds.</summary>
 internal double Clock=>(At-Started)/(double)Frequency;
 internal int Handed=>After-Before;

 /// <summary>The stop time: what the caller took, or now. Never a time still to come, so nothing is handed over before it is due.</summary>
 internal static long Moment(long? taken,long now)=>taken is long t&&t<now?t:now;

 /// <summary>Whole pictures due since the start. Exact: one clock step before a picture is due, it is not due.</summary>
 internal static int DueAt(long started,long at,long frequency,int fps){
  if(at<=started)return 0;
  var due=((Int128)at-started)*fps/frequency;
  return due>=int.MaxValue?int.MaxValue:(int)due;
 }

 /// <param name="open">False when this route is closing, failed or lost. Then nothing more goes out.</param>
 /// <param name="frames">Pictures handed over so far.</param>
 /// <param name="room">Places free in the queue. Only the caller fills it, so there can only be more a moment later.</param>
 /// <param name="handOver">Draws the desk once as it is now and hands that over for so many pictures, each with its own sound.</param>
 /// <param name="opened">Pictures handed over before the clock began, such as the one that opens a stream's connection. They were due, also if the stop comes before the first slot has passed.</param>
 internal static CaptureStop Run(long started,long at,long frequency,int fps,Func<bool> open,Func<int> frames,Func<int> room,Action<int> handOver,int opened=0){
  int due=Math.Max(opened,DueAt(started,at,frequency,fps)),before=0;
  CaptureStop end(CaptureEnd how,int after,string? problem=null)=>new(started,at,frequency,due,before,after,how,problem);
  try{
   before=frames();
   if(!open())return end(CaptureEnd.Closed,before);
   int owed=due-before;
   if(owed<0)return end(CaptureEnd.Failed,before);
   if(owed==0)return end(CaptureEnd.Complete,before);
   if(owed>Most)return end(CaptureEnd.Late,before);
   if(room()<owed)return end(CaptureEnd.NoRoom,before);
   handOver(owed);
   int after=frames();
   return end(after==due?CaptureEnd.Complete:CaptureEnd.Failed,after);
  }catch(Exception e){
   // The stop itself must still happen. The recording or stream ends with what was accepted, and its own finish reports a broken encoder.
   int after=before;try{after=frames();}catch(Exception){}
   return end(CaptureEnd.Failed,after,e.GetType().Name);
  }
 }
}
