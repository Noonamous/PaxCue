namespace Studio.Core;

/// <summary>
/// One start time for a recording and a stream that were asked for together. The recorder's helper needs a moment to open its file, so the recording says when it is ready.
/// Then the stream makes its encoder, and at once one time on the monotonic clock is chosen, from which both count their pictures. That way one stop time suits both.
/// A route that fails or is stopped says so too, and the other starts alone. Neither waits longer than <see cref="Limit"/>. A route started by itself does not use this.
/// </summary>
internal sealed class CaptureStart{
 /// <summary>Longer than a recorder may take: 10 s for its helper and 8 s for the app's own sound.</summary>
 internal static readonly TimeSpan Limit=TimeSpan.FromSeconds(20);
 readonly TaskCompletionSource<bool> recorder=new(TaskCreationOptions.RunContinuationsAsynchronously);
 readonly TaskCompletionSource<long?> moment=new(TaskCreationOptions.RunContinuationsAsynchronously);
 /// <summary>Done when the recorder is ready for its first picture, or will not start.</summary>
 internal Task Recorder=>recorder.Task;
 internal void RecorderReady()=>recorder.TrySetResult(true);
 internal void RecorderGone()=>recorder.TrySetResult(false);
 /// <summary>Done when the stream has begun, with the common start time, or will not begin, without a time. The first word is final.</summary>
 internal Task<long?> Moment=>moment.Task;
 /// <summary>The stream counts from this time. It is the common one only if the recorder was ready before, so no recording ever counts from a time at which its helper was still opening.</summary>
 internal void StreamBegan(long at)=>moment.TrySetResult(recorder.Task is {IsCompletedSuccessfully:true,Result:true}?at:null);
 internal void StreamGone()=>moment.TrySetResult(null);
 /// <summary>For the recorder, when it has waited: the common time, or null if it starts by itself. Then it counts from its own start, and a stream that comes later does too.</summary>
 internal long? Common(){moment.TrySetResult(null);return moment.Task.Result;}

 /// <summary>Waits for a part of a start. True when it is done and the start is still wanted. It looks often, because a slide's permission can end without a word.</summary>
 internal static async Task<bool> Wanted(Task part,Func<bool> wanted){
  while(!part.IsCompleted){
   if(!wanted())return false;
   await Task.WhenAny(part,Task.Delay(50));
  }
  if(!wanted())return false;
  await part;return true;
 }
 /// <summary>As above, but no longer than <see cref="Limit"/>, and without an opinion on how the part ended.</summary>
 internal static Task<bool> WantedInTime(Task part,Func<bool> wanted)=>Wanted(Task.WhenAny(part,Task.Delay(Limit)),wanted);
}
