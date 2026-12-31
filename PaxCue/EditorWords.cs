using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Typing straight onto the slide. Highlighted letters can have their own font, size, color and weight.
public sealed partial class VisualEditor{
 RichTextBox? words;Grid? wordsFrame;Guid wordsId;double wordsScale=1;bool wordsTouched;
 internal RichTextBox? WordsBox=>words;
 const string FinishTypingHint="Press Esc to finish editing.";
 bool HasLetters=>words is {Selection.IsEmpty:false};
 internal void BeginWords(Guid id,bool all){
  CommitWords();CommitFields();var e=author.Get(id);if(e.Type!=ShapeType.Text)return;if(e.Locked){info.Text="Unlock the object before editing it.";return;}if(e.Binding!="None"){info.Text="These words come from "+e.Binding.ToLowerInvariant()+". Change that under Linked value.";return;}
  if(!picks.Contains(id)||picks.Count>1){picks.Clear();picks.AddRange(e.ObjectGroup==null?[id]:Family(id));selected=id;SyncList();Inspect();}
  wordsId=id;wordsScale=Surface.FittedSize(e)/e.Size;wordsTouched=false;var ink=Ink(e.Color);
  words=new RichTextBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0),FocusVisualStyle=null,CaretBrush=ink,SelectionBrush=Ui.Blue,SelectionOpacity=.45,IsInactiveSelectionHighlightEnabled=true,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,UndoLimit=200,FlowDirection=Surface.RightToLeft(e.Value,e.Reading)?FlowDirection.RightToLeft:FlowDirection.LeftToRight,
   VerticalAlignment=(e.Decoration?.Vertical??"Center") switch{"Top"=>VerticalAlignment.Top,"Bottom"=>VerticalAlignment.Bottom,_=>VerticalAlignment.Center}};
  System.Windows.Automation.AutomationProperties.SetName(words,"Words on the slide");TextOptions.SetTextFormattingMode(words,TextFormattingMode.Ideal);words.Document=Write(e,ink,wordsScale);
  words.TextChanged+=(_,_)=>{
   if(words==null||wordsId!=e.Id)return;
   wordsTouched=true;
   var (text,styles)=Read(e,words,wordsScale);
   inspecting=true;
   try{value.Text=text;}finally{inspecting=false;}
   QueueDraft(()=>{
    if(words==null||wordsId!=e.Id||text.Length>20000)return author.Current;
    var next=e.Value.Replace("\r\n","\n")==text&&(e.TextStyles??[]).SequenceEqual(styles)?e:
     e with{Value=text,TextStyles=styles.Length==0?null:styles,Chords=text==e.Value?e.Chords:ChordSong.Remap(e.Value,text,e.Chords)};
    var scene=author.Current with{Elements=author.Current.Elements.Select(x=>x.Id==e.Id?next:x).ToArray()};
    Workspace.ValidateScene(scene);
    return scene;
   });
  };
  words.SelectionChanged+=(_,_)=>SyncBar();
  // Pasted text takes the look of the words around it.
  DataObject.AddPastingHandler(words,(_,a)=>{if(a.DataObject.GetData(DataFormats.UnicodeText) is string t){a.DataObject=new DataObject(DataFormats.UnicodeText,t);a.FormatToApply=DataFormats.UnicodeText;}else a.CancelCommand();});
  words.PreviewKeyDown+=(_,k)=>{if(k.Key==Key.Escape||k.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){Guarded(CommitWords);canvasHost.Focus();k.Handled=true;}};
  wordsFrame=new Grid{Width=e.W,Height=e.H,RenderTransformOrigin=Shade.Middle,RenderTransform=new RotateTransform(e.Rotation),Background=Brushes.Transparent};wordsFrame.Children.Add(words);wordsFrame.MouseLeftButtonDown+=(_,m)=>{words?.Focus();m.Handled=true;};Canvas.SetLeft(wordsFrame,e.X);Canvas.SetTop(wordsFrame,e.Y);Paint();
  words.Focus();if(all)words.SelectAll();else words.CaretPosition=words.Document.ContentEnd;info.Text=FinishTypingHint;SyncBar();
 }
 internal static SolidColorBrush Ink(string color)=>new(ColorPicker.Parse(color)??Colors.White);
 internal static TextDecorationCollection Lines(bool under,bool strike){var t=new TextDecorationCollection();if(under)t.Add(TextDecorations.Underline[0]);if(strike)t.Add(TextDecorations.Strikethrough[0]);return t;}
 internal static FlowDocument Write(Element e,Brush ink,double wordsScale){
  var style=e.Decoration??new Decoration();var doc=new FlowDocument{PagePadding=new Thickness(0),FontFamily=new FontFamily(e.Font),FontSize=e.Size*wordsScale,FontWeight=e.Bold?FontWeights.Bold:FontWeights.Normal,FontStyle=e.Italic?FontStyles.Italic:FontStyles.Normal,Foreground=ink,TextAlignment=Enum.TryParse<TextAlignment>(e.Align,out var side)?side:TextAlignment.Center};
  int at=0;foreach(var line in e.Value.Replace("\r\n","\n").Split('\n')){
   var p=new Paragraph{Margin=new Thickness(0)};if(style.LineSpacing>0){p.LineHeight=e.Size*wordsScale*style.LineSpacing;p.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;}int end=at+line.Length,i=at;var spans=e.Value.Contains('\r')?RichText.Remap(e.Value,e.Value.Replace("\r\n","\n"),e.TextStyles):e.TextStyles??[];
   while(i<end){
    var span=spans.FirstOrDefault(s=>s.Start<=i&&s.End>i);int stop=span!=null?Math.Min(end,span.End):Math.Min(end,spans.Where(s=>s.Start>i).Select(s=>s.Start).DefaultIfEmpty(end).Min());var r=new Run(line[(i-at)..(stop-at)]);var s=span?.Style;
    if(s?.Font!=null)r.FontFamily=new FontFamily(s.Font);if(s?.Size is double size)r.FontSize=Math.Max(1,size*wordsScale);if(s?.Bold is bool b)r.FontWeight=b?FontWeights.Bold:FontWeights.Normal;if(s?.Italic is bool t)r.FontStyle=t?FontStyles.Italic:FontStyles.Normal;if(s?.Color!=null)r.Foreground=Ink(s.Color);
    bool under=s?.Underline??style.Underline,strike=s?.Strike??style.Strike;if(under||strike)r.TextDecorations=Lines(under,strike);p.Inlines.Add(r);i=stop;
   }
   doc.Blocks.Add(p);at=end+1;
  }
  return doc;
 }
 internal static (string Text,TextStyleSpan[] Styles) Read(Element e,RichTextBox words,double wordsScale){
  var text=new StringBuilder();var spans=new List<TextStyleSpan>();var style=e.Decoration??new Decoration();var ink=Ink(e.Color).Color;double size=e.Size*wordsScale;
  void run(Run r){
   if(r.Text.Length==0)return;var lines=r.TextDecorations??[];bool under=lines.Any(x=>x.Location==TextDecorationLocation.Underline),strike=lines.Any(x=>x.Location==TextDecorationLocation.Strikethrough),bold=r.FontWeight.ToOpenTypeWeight()>=600,italic=r.FontStyle!=FontStyles.Normal;
   var made=new TextRunStyle(r.Foreground is SolidColorBrush c&&c.Color!=ink?c.Color.A==255?$"#{c.Color.R:X2}{c.Color.G:X2}{c.Color.B:X2}":c.Color.ToString():null,r.FontFamily.Source!=e.Font?r.FontFamily.Source:null,Math.Abs(r.FontSize-size)>.05?Math.Clamp(Math.Round(r.FontSize/wordsScale,1),1,500):null,bold!=e.Bold?bold:null,italic!=e.Italic?italic:null,under!=style.Underline?under:null,strike!=style.Strike?strike:null);
   if(!made.Empty)spans.Add(new(text.Length,r.Text.Length,made));text.Append(r.Text);
  }
  void walk(InlineCollection all){foreach(var i in all)if(i is Run r)run(r);else if(i is LineBreak)text.Append('\n');else if(i is Span s)walk(s.Inlines);}
  bool first=true;foreach(var p in words.Document.Blocks.OfType<Paragraph>()){if(!first)text.Append('\n');first=false;walk(p.Inlines);}var made=text.ToString();return(made,RichText.Compact(spans.Where(s=>RichText.Boundary(made,s.Start)&&RichText.Boundary(made,s.End))));
 }
 internal void CommitWords(){
  if(words==null)return;if(!wordsTouched){CloseWords();return;}
  var e=author.Current.Elements.FirstOrDefault(x=>x.Id==wordsId);if(e==null){CloseWords();return;}var (text,styles)=Read(e,words,wordsScale);if(text.Length>20000)throw new InvalidOperationException("These words are too long for one object.");CloseWords();
  var plain=e.Value.Replace("\r\n","\n");var kept=styles.Length==0?null:styles;if(plain==text&&(e.TextStyles??[]).SequenceEqual(styles)){Refresh();return;}
  author.Change(e with{Value=text,TextStyles=kept,Chords=text==e.Value?e.Chords:ChordSong.Remap(e.Value,text,e.Chords)});Refresh();
 }
 void CloseWords(){if(info.Text==FinishTypingHint)info.Text="";words=null;wordsFrame=null;wordsTouched=false;Paint();SyncBar();}
 // ---- Styling the highlighted letters ------------------------------------------------------
 void Letters(DependencyProperty what,object to){wordsTouched=true;words!.Selection.ApplyPropertyValue(what,to);words.Focus();SyncBar();}
 /// <summary>With letters highlighted only those change. Otherwise the whole object does, and typing carries on where it was.</summary>
 void Restyle(Action whole){
  if(words==null){whole();return;}var id=wordsId;int caret=words.Document.ContentStart.GetOffsetToPosition(words.CaretPosition);CommitWords();whole();BeginWords(id,false);if(words?.Document.ContentStart.GetPositionAtOffset(caret) is TextPointer back)words.CaretPosition=back;
 }
 internal void Flip(CheckBox source,string kind){
  if(!HasLetters){Restyle(()=>{source.IsChecked=source.IsChecked!=true;CommitFields();});return;}var s=words!.Selection;
  if(kind=="Bold")Letters(TextElement.FontWeightProperty,s.GetPropertyValue(TextElement.FontWeightProperty) is FontWeight w&&w.ToOpenTypeWeight()>=600?FontWeights.Normal:FontWeights.Bold);
  else if(kind=="Italic")Letters(TextElement.FontStyleProperty,s.GetPropertyValue(TextElement.FontStyleProperty) is FontStyle f&&f!=FontStyles.Normal?FontStyles.Normal:FontStyles.Italic);
  else{var now=s.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection??[];bool under=now.Any(x=>x.Location==TextDecorationLocation.Underline),strike=now.Any(x=>x.Location==TextDecorationLocation.Strikethrough);Letters(Inline.TextDecorationsProperty,kind=="Underline"?Lines(!under,strike):Lines(under,!strike));}
 }
 internal void LettersColor(string hex)=>Letters(TextElement.ForegroundProperty,Ink(hex));
 void SetFont(string name){if(HasLetters)Letters(TextElement.FontFamilyProperty,new FontFamily(name));else Restyle(()=>{font.Text=name;CommitFields();});}
 void SetSize(double to){to=Math.Clamp(to,1,500);if(HasLetters)Letters(TextElement.FontSizeProperty,to*wordsScale);else Restyle(()=>{size.Text=N(to);CommitFields();});}
}
