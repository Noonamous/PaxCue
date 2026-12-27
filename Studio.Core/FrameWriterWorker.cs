namespace Studio.Core;

// Each active writer has one long-lived, blocking file or pipe consumer. Keep
// those waits out of the shared thread pool used by imports, audio and timers.
// Creation is per session, never per frame. Producers remain bounded and nonblocking.
internal static class FrameWriterWorker{
 internal static Task Start(Action consume)=>Task.Factory.StartNew(consume,CancellationToken.None,
  TaskCreationOptions.LongRunning|TaskCreationOptions.DenyChildAttach,TaskScheduler.Default);
}
