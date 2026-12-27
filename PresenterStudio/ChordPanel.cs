using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 void TransposeSong(){
  if(Selected is not Presentation p)return;
  var panel=new StackPanel{Margin=new Thickness(20)};
  var w=Dialog("Transpose song chords",panel,520,480);
  var title=Heading("");title.Text=p.Title;title.ToolTip=p.Title;title.Margin=new Thickness(0,0,0,6);title.FontSize=18;panel.Children.Add(title);

  var key=p.Metadata?.Key??"";
  bool hasKey=!string.IsNullOrWhiteSpace(key);
  var row=new Grid();panel.Children.Add(row);
  void column(int index,string label,FrameworkElement field){
   row.ColumnDefinitions.Add(new ColumnDefinition());
   var group=new StackPanel{Margin=new Thickness(0,0,12,0)};
   Grid.SetColumn(group,index);row.Children.Add(group);group.Children.Add(Label(label));group.Children.Add(field);
   AutomationProperties.SetName(field,T(label));
  }
  var step=new ComboBox{ItemsSource=Enumerable.Range(-12,25),SelectedIndex=12};
  column(0,"Semitones",step);
  var flats=new CheckBox{Content=T("Prefer flat names"),Foreground=TextMain,Margin=new Thickness(0,12,0,10)};
  var notation=new ComboBox{ItemsSource=Enum.GetValues<ChordDisplay>(),SelectedIndex=0};
  var destination=Small("",16,TextMain);destination.MinHeight=28;
  if(hasKey){
   var current=Small("",16);current.Text=key;current.MinHeight=28;
   column(1,"Current key",current);column(2,"New key",destination);
   column(3,"Preview notation",notation);notation.ToolTip=T("Nashville and Roman numerals use the major scale of the selected key.");
  }
  panel.Children.Add(flats);
  // Read the first lines that actually contain chords, even after an opening title or announcement.
  // Limit the interactive preview; only Apply processes the full song.
  var sample=p.Cues.SelectMany(c=>c.Visual.Elements)
   .Where(e=>e.Type==ShapeType.Text&&!e.Hidden&&e.Opacity>0&&e.Binding=="None"&&e.Chords is {Length:>0})
   .SelectMany(SongCharts.Typed).Select(ChartMusic.Parse)
   .Where(line=>line.Tokens.Any(t=>t.Kind==ChartMark.Chord)).Take(3).ToArray();
  var hasNotes=sample.Length>0||p.Cues.Any(c=>c.Visual.Elements.Any(e=>e.Chords?.Any(chord=>ChordNotation.IsChord(chord.Label))==true));
  var preview=new ChartText{Size=17,Margin=new Thickness(0,2,0,10)};
  if(sample.Length>0)panel.Children.Add(preview);
  else if(!hasKey&&!hasNotes)panel.Children.Add(Note("No chords to transpose"));
  var apply=Primary(Btn("Apply to draft",()=>{
   if(step.SelectedItem is int by&&by!=0){Replace(ChordSong.Transpose(p,by,flats.IsChecked==true));w.Close();}
  }));
  var close=Btn("Cancel",w.Close);close.IsCancel=true;
  panel.Children.Add(apply);panel.Children.Add(close);
  void update(){
   if(step.SelectedItem is not int by)return;
   var style=notation.SelectedItem is ChordDisplay choice?choice:ChordDisplay.Letters;
   var useFlats=flats.IsChecked==true;
   var next=ChordNotation.TransposeKey(key,by,useFlats);
   destination.Text=next;destination.Foreground=by==0?TextMuted:Ui.Sky;
   apply.IsEnabled=by!=0&&(hasKey||hasNotes);
   preview.Lines=sample.Select(l=>l with{Tokens=l.Tokens.Select(t=>t.Kind==ChartMark.Chord
    ?t with{Label=ChordNotation.Format(ChordSong.Shift(t.Label,by,useFlats),next,style)}:t).ToArray()}).ToArray();
  }
  step.SelectionChanged+=(_,_)=>update();notation.SelectionChanged+=(_,_)=>update();
  flats.Click+=(_,_)=>update();update();w.ShowDialog();
 }
}
