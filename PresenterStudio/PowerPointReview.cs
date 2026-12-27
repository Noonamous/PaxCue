using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 const string DeckLimits="Timing, actions, media playback, chord metadata, transitions and custom stage layouts are omitted.";
 const string DeckPrivacy="Hidden objects and live text fields are omitted.";
 Presentation? ReviewPowerPoint(Presentation source,bool? verificationChoice=null){
  if(source.Cues.Length is <1 or >500)throw new InvalidDataException(T("Choose a presentation with 1 to 500 slides."));
  var panel=new StackPanel{Margin=new Thickness(20)};
  var w=Dialog("Review PowerPoint export",panel,590,435);
  panel.Children.Add(TransferTitle(source.Title));
  int withNotes=source.Cues.Count(c=>!string.IsNullOrWhiteSpace(c.Notes));
  int hidden=source.Cues.Sum(c=>c.Visual.Elements.Count(e=>e.Hidden||e.Binding!="None"||e.Opacity<=0));
  string counts=TransferCount(source.Cues.Length,"slide","slides");
  if(withNotes>0)counts+="     "+withNotes+" "+T("with notes");
  if(hidden>0)counts+="     "+hidden+" "+T("hidden or live objects");
  panel.Children.Add(TransferInfo(counts));
  panel.Children.Add(TransferInfo(T("Slides keep editable text, supported shapes and embedded pictures."),TextMain));
  panel.Children.Add(Note(DeckLimits));
  if(hidden>0)panel.Children.Add(Note(DeckPrivacy));
  var include=new CheckBox{Content=T("Include private slide notes"),IsChecked=false,IsEnabled=withNotes>0,Margin=new Thickness(0,6,0,4),Foreground=TextMain};
  if(withNotes>0){panel.Children.Add(include);panel.Children.Add(TransferPrivacy(include));}
  Presentation? approved=null;
  var save=Primary(Btn("Choose PowerPoint file…",()=>{
   approved=include.IsChecked==true?source:source with{Cues=source.Cues.Select(c=>c with{Notes=""}).ToArray()};
   w.Close();
  }));
  var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;panel.Children.Add(TransferActions(save,cancel));
  if(verify){
   w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();w.UpdateLayout();
   Must(include.IsChecked==false&&include.IsEnabled==(withNotes>0),"PowerPoint notes must require opt-in");
   if(verificationChoice==true)include.IsChecked=true;
   if(verificationChoice==false)SaveWindow("powerpoint-privacy.png",w);
   (verificationChoice==null?cancel:save).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }else w.ShowDialog();
  return approved;
 }
 async void ExportPowerPoint(){
  if(!CanWriteWorkspace()||!WorkspaceReady(false))return;
  if(nativeExport!=null){state.Text=T("Wait for the current transfer to finish.");return;}
  if(Selected is not Presentation p){state.Text=T("Choose a library presentation");return;}
  try{
   var approved=ReviewPowerPoint(p);if(approved==null)return;
   var title=string.Concat(p.Title.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'-':c)).Trim(' ','.');
   var picker=new SaveFileDialog{Filter="PowerPoint|*.pptx",FileName=(title==""?"Presentation":title)+".pptx",OverwritePrompt=true};
   if(picker.ShowDialog(this)!=true||!CanWriteWorkspace()||!WorkspaceReady(false))return;
   if(!ExportPathAllowed(picker.FileName,".pptx"))return;
   var file=new ReviewedExport(picker.FileName);
   using var stop=nativeExport=new();
   string[] warnings;
   try{
    state.Text=T("Exporting. You can keep running the service.");
    warnings=await Task.Run(()=>PptxExport.Write(approved,file,stop.Token));
   }finally{if(ReferenceEquals(nativeExport,stop))nativeExport=null;}
   state.Text=string.Format(T("Saved {0}."),Path.GetFileName(picker.FileName));
   var extra=warnings.Where(x=>x!=DeckLimits&&x!=DeckPrivacy).ToArray();
   if(extra.Length==0)return;
   var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("PowerPoint export review",panel,580,360);
   panel.Children.Add(TransferTitle(state.Text));
   foreach(var warning in extra)panel.Children.Add(Note(T(warning)));
   panel.Children.Add(TransferActions(Primary(Btn("Done",w.Close))));w.ShowDialog();
  }catch(OperationCanceledException){state.Text=T("Export cancelled. Nothing was saved.");}
  catch(Exception e){state.Text=e.Message;state.Foreground=Warn;}
 }
}
