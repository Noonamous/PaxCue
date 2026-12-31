#if !MAC
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 string EncoderFile=>PreferenceFile("stream-encoder.config");
 StreamingEncoder.Choice CurrentEncoder()=>StreamingEncoder.Detect(EncoderFile,AppPlaces.Home);
 string StreamingEncoderStatus()=>T(CurrentEncoder().Source);
 void StreamingEncoderSettings()=>ChooseEncoder(settingsView??this,CurrentEncoder(),false);
 StreamingEncoder.Checked? ChooseEncoder(Window parent,StreamingEncoder.Choice initial,bool continueToStream){
  var guide=new EncoderGuide(this,parent,initial,continueToStream);
  Present(guide.Window);
  return guide.Result;
 }
 sealed class EncoderGuide{
  readonly MainWindow desk;
  readonly CancellationTokenSource lifetime=new();
  readonly TextBlock source=Ui.Words("",13,Ui.Soft,true),status=ProductionStatus();
  readonly TextBox file=new(){IsReadOnly=true,MinHeight=36,TextWrapping=TextWrapping.Wrap,
   MaxLines=3,Padding=new Thickness(10,6,10,6),VerticalContentAlignment=VerticalAlignment.Center};
  readonly Button browse,find,check,accept;
  StreamingEncoder.Choice selected=StreamingEncoder.Empty;
  StreamingEncoder.Checked? ready;
  internal Window Window{get;}
  internal Task Pending{get;private set;}=Task.CompletedTask;
  internal StreamingEncoder.Checked? Result{get;private set;}

  internal EncoderGuide(MainWindow desk,Window owner,StreamingEncoder.Choice initial,bool continueToStream){
   this.desk=desk;
   var root=new DockPanel();
   Window=desk.Sheet("Set up streaming",root,668,508);
   Window.Owner=owner;
   Window.MinWidth=Math.Min(Window.Width,486);
   Window.MinHeight=Math.Min(Window.Height,384);
   Window.Closed+=(_,_)=>{lifetime.Cancel();lifetime.Dispose();};

   var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   var body=new StackPanel{Margin=new Thickness(24,18,24,12)};scroll.Content=body;
   var header=new DockPanel();
   DockPanel.SetDock(source,Dock.Right);header.Children.Add(source);
   header.Children.Add(Ui.Words("Streaming encoder",23,Ui.Text,true));body.Children.Add(header);
   var intro=Note("Streaming needs your own copy of FFmpeg. Recording works without it. Check encoder runs an offline test.");
   intro.Margin=new Thickness(0,5,0,12);body.Children.Add(intro);

   browse=ProductionField(desk.Mini("Browse…",Browse),"Browse…","Select ffmpeg.exe");
   find=ProductionField(desk.Mini("Find automatically",()=>Pending=Find()),"Find automatically");
   check=ProductionField(desk.Mini("Check encoder",()=>Pending=Check()),"Check encoder");
   accept=Primary(desk.Mini(continueToStream?"Continue":"Use encoder",Accept));
   AutomationProperties.SetName(accept,(string)accept.Content);
   var cancel=ProductionField(desk.Mini("Cancel",Window.Close),"Cancel");
   ProductionField(file,"Streaming encoder");
   body.Children.Add(ProductionLine(file,browse));
   var options=ProductionActions(find,check);options.Margin=new Thickness(0,8,0,0);
   body.Children.Add(options);
   status.Margin=new Thickness(0,4,0,0);body.Children.Add(status);
   if(desk.cueStream!=null){
    var notice=Note("Changing the encoder revokes permission for slides to start a stream.");
    notice.Foreground=Warn;body.Children.Add(notice);
   }

   body.Children.Add(new Border{Background=Ui.Line,Height=1,Margin=new Thickness(0,16,0,12)});
   var help=ProductionField(desk.Mini("Open ffmpeg.org",Downloads),"Open ffmpeg.org",StreamingEncoder.DownloadPage);
   foreach(var button in new[]{browse,find,check,help,cancel,accept}){
    button.MinHeight=32;button.FontSize=13;button.Padding=new Thickness(12,5,12,5);
   }
   body.Children.Add(ProductionLine(Ui.Words("Get FFmpeg for Windows",16,Ui.Text,true),help));
   void step(int n,string label){
    var line=new DockPanel{Margin=new Thickness(0,10,0,0)};
    var index=Ui.Words(n.ToString(),14,Ui.Sky,true);
    index.Width=24;index.VerticalAlignment=VerticalAlignment.Top;
    DockPanel.SetDock(index,Dock.Left);line.Children.Add(index);
    var text=Note(label);text.Foreground=Ui.Text;text.Margin=new Thickness();text.FontSize=14;
    line.Children.Add(text);body.Children.Add(line);
   }
   step(1,"Under Windows EXE Files, choose Windows builds from gyan.dev.");
   step(2,"Download ffmpeg-release-essentials.zip from release builds. Right-click the ZIP and choose Extract All.");
   step(3,@"Choose Find automatically or browse to bin\ffmpeg.exe. Check that you trust the file, then choose Check encoder.");

   var actions=ProductionActions(cancel,accept);
   actions.HorizontalAlignment=HorizontalAlignment.Right;
   actions.Margin=new Thickness(16,12,16,8);
   var footer=new Border{Background=Ui.Panel,BorderBrush=Ui.Line,BorderThickness=new Thickness(0,1,0,0),Child=actions};
   // Explicit tab order follows the reading order, even with a fixed footer.
   file.TabIndex=0;browse.TabIndex=1;find.TabIndex=2;check.TabIndex=3;help.TabIndex=4;cancel.TabIndex=5;accept.TabIndex=6;
   DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);root.Children.Add(scroll);
   Select(initial);
   Window.Loaded+=(_,_)=>{if(!desk.verify)(selected.Available?check:browse).Focus();};
  }
  async Task Find(){
   var stop=lifetime.Token;
   browse.IsEnabled=find.IsEnabled=check.IsEnabled=accept.IsEnabled=false;
   ready=null;
   // Checking the common extraction directories is opt-in and never probes
   // a program. The operator still has to check it and accept the result.
   var installed=StreamingEncoder.Automatic(AppPlaces.Home);
   var choice=installed.Available?installed:await Task.Run(()=>StreamingEncoder.FromDownloads(StreamingEncoder.Downloads));
   if(stop.IsCancellationRequested)return;
   browse.IsEnabled=find.IsEnabled=true;
   Select(choice);
   if(!desk.verify)(choice.Available?check:browse).Focus();
  }
  void Browse(){
   var downloads=StreamingEncoder.Downloads;
   var start=selected.Available?Path.GetDirectoryName(selected.Path)!:
    StreamingEncoder.Local(downloads)&&Directory.Exists(downloads)?downloads:AppPlaces.Home;
   var dialog=new OpenFileDialog{Title=T("Select ffmpeg.exe"),Filter="FFmpeg|ffmpeg.exe",FileName="ffmpeg.exe",
    ClientGuid=new Guid("60da590a-fb54-4720-82c9-aab1a93797cb"),InitialDirectory=start,
    CheckFileExists=true,CheckPathExists=true,Multiselect=false,AddExtension=false,DereferenceLinks=false,RestoreDirectory=true,AddToRecent=false};
   if(dialog.ShowDialog(Window)==true)Select(StreamingEncoder.Select(dialog.FileName));
  }
  void Downloads(){
   if(desk.verify)return;
   try{
    using var browser=Process.Start(new ProcessStartInfo(StreamingEncoder.DownloadPage){UseShellExecute=true});
   }catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException){
    Report("Open https://ffmpeg.org/download.html in a browser.",true);
   }
  }
  void Report(string message,bool error=false){
   status.Text=T(message);status.Foreground=error?Warn:ready!=null?Good:Ui.Soft;
   status.BringIntoView();
  }
  void CheckCaption(string label){
   check.Content=T(label);AutomationProperties.SetName(check,T(label));
  }
  internal void Select(StreamingEncoder.Choice choice){
   selected=choice;ready=null;accept.IsEnabled=false;
   source.Text=T(choice.Source);
   file.Text=choice.Available?choice.Path:T("Select ffmpeg.exe");
   file.ToolTip=file.Text;file.Foreground=choice.Available?Ui.Text:Ui.Soft;
   file.CaretIndex=file.Text.Length;file.ScrollToEnd();
   check.IsEnabled=choice.Available;CheckCaption("Check encoder");
   Report(choice.Problem??(choice.Available?"Only check a copy you trust. PaxCue remembers your choice on this PC.":
    "Choose an installed copy or follow the Windows steps below."),choice.Problem!=null);
  }
  async Task Check(){
   if(!selected.Available||!check.IsEnabled)return;
   var stop=lifetime.Token;
   var target=selected;
   ready=null;browse.IsEnabled=find.IsEnabled=check.IsEnabled=accept.IsEnabled=false;
   Report("Checking FFmpeg…");
   try{
    var result=await Task.Run(()=>StreamingEncoder.CheckAsync(target,stop),stop);
    if(stop.IsCancellationRequested||selected!=target)return;
    ready=result;Report(result.Description);accept.IsEnabled=true;
    if(!desk.verify)accept.Focus();
   }catch(OperationCanceledException) when(stop.IsCancellationRequested){}
   catch(InvalidDataException e){if(!stop.IsCancellationRequested)Report(e.Message,true);}
   finally{
    if(!stop.IsCancellationRequested){browse.IsEnabled=find.IsEnabled=check.IsEnabled=true;CheckCaption("Check again");}
   }
  }
  void Accept(){
   if(ready==null||!accept.IsEnabled)return;
   if(desk.streamOpening||desk.streamEnding||desk.streamShutdown||desk.liveStream!=null){
    Report("Stop streaming before changing the connection.",true);return;
   }
   try{StreamingEncoder.Remember(desk.EncoderFile,ready);}
   catch(IOException){Report(StreamingEncoder.SaveFailed,true);return;}
   if(desk.cueStream is {} approval&&(approval.EncoderDigest!=ready.Digest||!approval.Executable.Equals(ready.Path,StringComparison.OrdinalIgnoreCase))){
    desk.cueStream=null;desk.pendingStream=0;
    desk.state.Text=T("Encoder changed. Review streaming permissions before starting from slides.");
   }
   // Starting a destination of the ended stream again uses this one too, and not the one that was replaced.
   if(desk.streamRun is {} run)desk.streamRun=run with{Executable=ready.Path,EncoderDigest=ready.Digest,Outputs=ready.Outputs};
   Result=ready;Window.Close();
  }
 }
}
#endif
