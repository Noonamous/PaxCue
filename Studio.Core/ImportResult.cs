namespace Studio.Core; public sealed record ImportResult(Presentation Presentation,string[] Warnings,NativeLink[]? Links=null,NativeTimeline? Timeline=null);
