using System.IO;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> TestMedia(){
  var before=engine.State;
  var paths=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets"));
  var wave=Path.Combine(paths,"silent.wav");var avi=Path.Combine(paths,"color-bars.avi");
  if(!File.Exists(wave)||!File.Exists(avi))throw new IOException("Synthetic media fixtures missing.");
  media.SetVolume(0,true);media.PlayAudio(wave);
  for(int i=0;i<50&&!media.AudioReady;i++)await Task.Delay(100);
  if(!media.AudioReady)throw new InvalidOperationException("Audio decoder did not open: "+media.AudioStatus);
  await Task.Delay(200);
  if(media.AudioDuration.TotalSeconds<3.5)throw new InvalidOperationException("Incorrect actual audio length");
  media.TogglePause(true);if(media.AudioPlaying)throw new InvalidOperationException("Audio pause failed");
  media.Seek(true,1);
  if(media.AudioPosition.TotalSeconds<0.8)throw new InvalidOperationException("Audio seek failed");
  var scene=new Scene("Video fixture",[new(Guid.NewGuid(),ShapeType.Video,avi,0,0,1920,1080)]);
  engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,scene));
  var id=scene.Elements[0].Id;
  for(int i=0;i<60&&!media.VideoReady(id);i++)await Task.Delay(100);
  string videoResult;
  if(media.VideoReady(id)){
   var v=media.Frame(id)!;
#if !MAC
   UpdateTransport();UpdateLayout();
   Must(clipPanel!.Shown()&&transportTarget.Items.Count==2,"audio and video playback sources appear together");
   transportTarget.SelectedItem=transportTarget.Items.OfType<ClipSource>().Single(t=>t.Video==id);
   Must(previewScrub.IsEnabled&&pauseClip!.IsEnabled,"active video is seekable");
   SaveWhole("studio-playback.png");
#endif
   media.SetVolume(.75,false);media.SetBusLevel(Plane.None,.8,false);media.SetBusLevel(Plane.Media,.4,true);var ag=media.ActualGain(true,null);var vg=media.ActualGain(false,id);
   if(ag==null||vg==null||Math.Abs(ag.Gain-.6)>.01||Math.Abs(vg.Gain-.3)>.01||ag.Muted||!vg.Muted)throw new InvalidOperationException("Decoded media gain and mute isolation failed");
   media.SetBusLevel(Plane.None,1,false);media.SetBusLevel(Plane.Media,1,false);media.SetVolume(0,true);
   var audioBefore=media.AudioPlaying;media.ToggleSingle(false,id);var vi=media.InspectSingle(false,id);if(!vi.Ready||vi.Playing||media.AudioPlaying!=audioBefore)throw new InvalidOperationException("Layer-specific transport isolation");media.SeekSingle(false,id,.5);if(media.InspectSingle(false,id).Position<.35)throw new InvalidOperationException("Actual selected video seek");media.RestartSingle(false,id);if(!media.InspectSingle(false,id).Playing)throw new InvalidOperationException("Actual video restart");if(v.NaturalVideoWidth!=160||v.NaturalVideoHeight!=96)throw new InvalidOperationException("Unexpected decoded video dimensions");
   engine.Take(0);if(!media.VideoReady(id)||!ReferenceEquals(v,media.Frame(id)))throw new InvalidOperationException("Cue interrupted background decoder");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));if(!media.VideoReady(id))throw new InvalidOperationException("Slide clear closed background video");
   var captureSurface=new Surface(){Bus=media};captureSurface.Draw(engine.State);await Task.Delay(200);var pixels=CaptureFrame(captureSurface,320,180);int center=(90*((320*3+3)&~3))+160*3;bool videoPixels=pixels[center+1]>30&&pixels[center+2]>15;videoResult="AVI video opened (160x96), background decoder persisted through cue and slide clear; layer-specific pause/seek/restart and independent software bus gain/mute verified; offscreen live video pixels "+(videoPixels?"available":"unavailable")+" ("+pixels[center]+","+pixels[center+1]+","+pixels[center+2]+")";
  }else{videoResult="AVI codec did not open in this environment; video path UNVERIFIED";}
  engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));
  if(media.VideoCount!=0||!media.AudioReady)throw new InvalidOperationException("Visual clear did not isolate audio transport");
#if !MAC
  UpdateTransport();
  Must(transportTarget.Items.Count==1&&transportTarget.SelectedItem is ClipSource{Audio:true},"clearing visuals leaves the audio controls available");
  BeginSeek();previewScrub.Value=3.1;
  // A direct play can legitimately reuse Guid.Empty. Identity must be that of
  // the actual decoder instance, not the token, file name or selected plane.
  media.PlayAudio(wave);
  for(int i=0;i<50&&!media.AudioReady;i++)await Task.Delay(100);
  Must(media.AudioReady,"replacement audio clip opened");if(media.AudioPlaying)media.TogglePause(true);
  var at=media.AudioPosition;FinishSeek();
  Must(Math.Abs(media.AudioPosition.TotalSeconds-at.TotalSeconds)<.12,"a stale seek must not move a replacement clip");
#endif
  media.StopAudio();if(media.AudioReady)throw new InvalidOperationException("Audio clear failed");
#if !MAC
  UpdateTransport();
  Must(!clipPanel!.Shown()&&transportTarget.Items.Count==0,"no playback controls after clearing the last source");
  if(!videoResult.Contains("UNVERIFIED")){
   var one=scene.Elements[0] with{Id=Guid.NewGuid()};var two=one with{Id=Guid.NewGuid()};
   engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Prop,new Scene("Two props",[one,two])));
   for(int i=0;i<60&&(!media.VideoReady(one.Id)||!media.VideoReady(two.Id));i++)await Task.Delay(100);
   UpdateTransport();
   Must(transportTarget.Items.Count==2&&transportTarget.Items.OfType<ClipSource>().All(c=>c.Plane==Plane.Prop),"prop clips missing from source picker");
   transportTarget.SelectedItem=transportTarget.Items.OfType<ClipSource>().Single(c=>c.Id==two.Id);
   engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Prop,new Scene("One prop",[two])));UpdateTransport();
   Must(transportTarget.SelectedItem is ClipSource {Number:0} selected&&selected.Id==two.Id,"remaining clip changed after another video was removed");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Prop));UpdateTransport();
   Must(!clipPanel!.Shown(),"playback still shown after clearing props");
  }
#endif
  int markerFires=0;var markerId=Guid.NewGuid();void mark(MediaMarker m){if(m.Id==markerId)markerFires++;}
  media.MarkerReached+=mark;
  var profile=new MediaProfile(wave,.1,1.2,false,0,true,"Fit",[new(markerId,.3,[],"Synthetic marker")]);
  media.PlayAudio(wave,profile);
  for(int i=0;i<40&&!media.AudioReady;i++)await Task.Delay(100);
  for(int i=0;i<40&&media.AudioPlaying;i++)await Task.Delay(100);
  media.MarkerReached-=mark;
  if(markerFires!=1||media.AudioPlaying)throw new InvalidOperationException("Trim or playback marker failed: "+markerFires+" / "+media.AudioPlaying);
  media.StopAudio();media.SetVolume(.75,false);
  return "silent WAV opened, duration/pause/seek and separate transport, trim-out and one-shot playback marker verified; "+videoResult;
 }
}
