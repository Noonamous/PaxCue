using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow {
 void MediaInspector(){
  if(mediaList.SelectedItem is not MediaItem item){state.Text="Select a media asset first.";return;}
  var prior=(doc.MediaProfiles??[]).FirstOrDefault(p=>string.Equals(p.Path,item.Path,StringComparison.OrdinalIgnoreCase));
  bool audio=MediaPlaylistRun.IsAudio(item.Path),picture=MediaPlaylistRun.IsImage(item.Path);
  var profile=prior??new MediaProfile(item.Path,Loop:!audio);
  var panel=new StackPanel{Margin=new Thickness(20,16,20,16)};
  bool hasMarkers=doc.Macros.Length>0||profile.Markers?.Length>0;
  bool twoColumns=!picture&&(hasMarkers||!audio);
  var w=Dialog("Media inspector",panel,Math.Min(twoColumns?842:520,SystemParameters.WorkArea.Width),700);
  var title=Ui.Words("",17,TextMain,true);title.Text=item.Label;title.ToolTip=item.Path;panel.Children.Add(title);
  var columns=new Grid();panel.Children.Add(columns);
  columns.ColumnDefinitions.Add(new());
  var playback=new StackPanel();columns.Children.Add(playback);
  var details=playback;
  if(twoColumns){
   details=new StackPanel{Margin=new Thickness(22,0,0,0)};
   columns.ColumnDefinitions.Add(new());Grid.SetColumn(details,1);columns.Children.Add(details);
  }
  var hint=ProductionStatus("",Warn);panel.Children.Add(hint);
  var culture=System.Globalization.CultureInfo.InvariantCulture;
  TextBox field(double? value)=>new(){Text=value?.ToString(culture)??""};
  CheckBox flag(string text,bool on)=>new(){Content=T(text),IsChecked=on,Foreground=TextMain,Margin=new Thickness(0,0,14,6)};
  var start=field(profile.InSeconds);var end=field(profile.OutSeconds);var gain=field(profile.Volume);
  var speed=field(profile.Speed);var fadeIn=field(profile.FadeIn);var fadeOut=field(profile.FadeOut);
  var plays=field(profile.Plays);var loop=flag("Loop clip",profile.Loop);var mute=flag("Mute clip",profile.Muted);
  var clear=flag("Clear it when it ends",profile.ClearAtEnd);
  if(!picture){
   playback.Children.Add(ProductionPair("In point (seconds)",start,"Out point (seconds)",end));
   ProductionField(end,"Out point (seconds)","Leave blank to play to the end.");
   playback.Children.Add(ProductionPair("Fade in (seconds)",fadeIn,"Fade out (seconds)",fadeOut));
   playback.Children.Add(ProductionPair("Clip volume (0–1)",gain,"Speed (0.1–4)",speed));
   playback.Children.Add(new WrapPanel{Margin=new Thickness(0,12,0,0),Children={mute,clear}});
   var repeat=ProductionPair("",loop,"Plays (0 = unlimited)",plays);
   ProductionField(loop,"Loop clip");playback.Children.Add(repeat);
   void enablePlays()=>plays.IsEnabled=loop.IsChecked==true;
   loop.VerticalAlignment=VerticalAlignment.Center;loop.Checked+=(_,_)=>enablePlays();loop.Unchecked+=(_,_)=>enablePlays();enablePlays();
  }
  var scale=new ComboBox{ItemsSource=new[]{"Fit","Fill","Stretch"},SelectedItem=profile.Scale};
  var flipH=flag("Mirror left to right",profile.FlipHorizontal);var flipV=flag("Mirror top to bottom",profile.FlipVertical);
  var treat=new ComboBox{ItemsSource=new[]{"None"}.Concat(MediaEffects.Names).ToArray(),SelectedItem=profile.Effect??"None"};
  var strength=field(profile.EffectAmount);
  if(!audio){
   details.Children.Add(Label("Image / video scaling"));details.Children.Add(ProductionField(scale,"Image / video scaling"));
   details.Children.Add(new WrapPanel{Margin=new Thickness(0,12,0,0),Children={flipH,flipV}});
   details.Children.Add(ProductionPair("Picture effect",treat,"Effect strength (0–1)",strength));
   treat.SelectionChanged+=(_,_)=>strength.IsEnabled=treat.SelectedIndex>0;strength.IsEnabled=treat.SelectedIndex>0;
  }
  double number(TextBox box,double min,double max){
   const System.Globalization.NumberStyles style=System.Globalization.NumberStyles.Float;
   if((double.TryParse(box.Text,style,culture,out var n)||double.TryParse(box.Text,style,System.Globalization.CultureInfo.CurrentCulture,out n))&&
      double.IsFinite(n)&&n>=min&&n<=max)return n;
   box.Focus();box.SelectAll();throw new InvalidDataException(string.Format(T("Enter a value from {0} to {1}."),min,max));
  }
  (double In,double? Out) trim(){
   double from=number(start,0,86400);
   double? to=string.IsNullOrWhiteSpace(end.Text)?null:number(end,0,86400);
   if(to<=from){end.Focus();end.SelectAll();throw new InvalidDataException(T("The out point must follow the in point."));}
   return(from,to);
  }
  var markers=(profile.Markers??[]).ToList();
  var list=ProductionField(new ListBox{Height=audio?136:82},"Playback action markers");
  if(!picture&&hasMarkers){
   details.Children.Add(Heading("Playback action markers"));
   var markerHint=Note("Add a marker to run a macro during playback.");
   markerHint.HorizontalAlignment=HorizontalAlignment.Center;markerHint.VerticalAlignment=VerticalAlignment.Center;
   markerHint.IsHitTestVisible=false;markerHint.Margin=new Thickness(12,0,12,0);markerHint.TextAlignment=TextAlignment.Center;
   details.Children.Add(new Grid{Children={list,markerHint}});
   var remove=Mini("Remove selected",()=>{
    if(list.SelectedIndex<0)return;
    int i=list.SelectedIndex;markers.RemoveAt(i);refresh(Math.Min(i,markers.Count-1));hint.Text="";
   });
   void refresh(int index=-1){
    markers=markers.OrderBy(x=>x.At).ToList();
    list.ItemsSource=markers.Select(m=>$"{m.At:0.##} s    {m.Label}").ToArray();
    list.SelectedIndex=index;markerHint.Visibility=markers.Count==0?Visibility.Visible:Visibility.Collapsed;
   }
   remove.IsEnabled=false;list.SelectionChanged+=(_,_)=>remove.IsEnabled=list.SelectedIndex>=0;
   if(doc.Macros.Length>0){
    var at=field(Math.Min(profile.OutSeconds??double.MaxValue,Math.Max(1,profile.InSeconds)));
    var action=new ComboBox{ItemsSource=doc.Macros,DisplayMemberPath="Name",SelectedIndex=0};
    details.Children.Add(ProductionPair("Time (seconds)",at,"Macro",action));
    details.Children.Add(ProductionActions(Mini("Add macro marker",()=>{
     if(action.SelectedItem is not Macro m)return;
     try{
      var (from,to)=trim();var time=number(at,from,to??86400);
      var id=Guid.NewGuid();markers.Add(new(id,time,m.Actions,m.Name));refresh();
      list.SelectedIndex=markers.FindIndex(x=>x.Id==id);hint.Text="";
     }catch(InvalidDataException e){hint.Text=e.Message;}
    }),remove));
   }else details.Children.Add(ProductionActions(remove));
   refresh();
  }
  var save=Primary(Mini("Save media profile (next take)",()=>{
   try{
    var edited=profile;
    if(!picture){
     var (from,to)=trim();
     int invalid=markers.FindIndex(x=>x.At<from||x.At>to);
     if(invalid>=0){list.SelectedIndex=invalid;list.Focus();throw new InvalidDataException(T("Extend the clip to include the selected marker or remove it."));}
     int count=profile.Plays;
     if(plays.IsEnabled&&(!int.TryParse(plays.Text,out count)||count<0||count>999)){
      plays.Focus();plays.SelectAll();throw new InvalidDataException(string.Format(T("Enter a value from {0} to {1}."),0,999));
     }
     edited=edited with{InSeconds=from,OutSeconds=to,Loop=loop.IsChecked==true,Volume=number(gain,0,1),Muted=mute.IsChecked==true,
      Markers=markers.ToArray(),Speed=number(speed,.1,4),FadeIn=number(fadeIn,0,30),FadeOut=number(fadeOut,0,30),Plays=count,ClearAtEnd=clear.IsChecked==true};
    }
    if(!audio)edited=edited with{Scale=(string)scale.SelectedItem,FlipHorizontal=flipH.IsChecked==true,FlipVertical=flipV.IsChecked==true,
     Effect=treat.SelectedIndex>0?(string)treat.SelectedItem:null,EffectAmount=strength.IsEnabled?number(strength,0,1):profile.EffectAmount};
    Rebase(doc with{MediaProfiles=(doc.MediaProfiles??[]).Where(p=>!string.Equals(p.Path,item.Path,StringComparison.OrdinalIgnoreCase)).Append(edited).ToArray()});
    w.Close();
   }catch(Exception e) when(e is InvalidDataException or InvalidOperationException or ArgumentException){hint.Text=e.Message;}
  }));
  var actions=ProductionActions(Mini("Cancel",w.Close),save);actions.HorizontalAlignment=HorizontalAlignment.Right;actions.Margin=new Thickness();panel.Children.Add(actions);
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
}
