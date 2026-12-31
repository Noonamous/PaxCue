using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Typing on the wall, and everything drawn over the slides.
public partial class MainWindow{
 internal sealed partial class WallEditor{
  RichTextBox? words;Grid? wordsFrame;Guid wordsId,wordsCue;double wordsScale=1;bool wordsTouched;internal RichTextBox? WordsBox=>words;
  bool Letters_=>words is{Selection.IsEmpty:false};
  internal void BeginWords(Guid id,Point? at){
   EndWords();Settle();var e=SceneNow.Elements.Single(x=>x.Id==id);if(!WallEdits.Words(e))return;pick=id;wordsId=id;wordsCue=cue;wordsScale=Surface.FittedSize(e)/e.Size;wordsTouched=false;var ink=VisualEditor.Ink(e.Color);
   words=new RichTextBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0),FocusVisualStyle=null,CaretBrush=ink,SelectionBrush=Ui.Sky,SelectionOpacity=.42,IsInactiveSelectionHighlightEnabled=true,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,UndoLimit=200,FlowDirection=Surface.RightToLeft(e.Value,e.Reading)?FlowDirection.RightToLeft:FlowDirection.LeftToRight,
    VerticalAlignment=(e.Decoration?.Vertical??"Center") switch{"Top"=>VerticalAlignment.Top,"Bottom"=>VerticalAlignment.Bottom,_=>VerticalAlignment.Center}};
   // Without this Windows draws large zoomed letters as nothing at all.
   AutomationProperties.SetName(words,"Words on the slide");TextOptions.SetTextFormattingMode(words,TextFormattingMode.Ideal);words.Document=VisualEditor.Write(e,ink,wordsScale);
   // Words that stop fitting get smaller while they are typed, just as they will on screen.
   words.TextChanged+=(_,_)=>{wordsTouched=true;if(words==null)return;var (text,styles)=VisualEditor.Read(e,words,wordsScale);double k=text==""?1:Surface.FittedSize(e with{Value=text,TextStyles=styles.Length==0?null:styles,Chords=null})/e.Size/wordsScale;if(words.LayoutTransform is ScaleTransform now?Math.Abs(now.ScaleX-k)>.001:Math.Abs(k-1)>.001){words.LayoutTransform=new ScaleTransform(k,k);words.Width=e.W/k;}};
   DataObject.AddPastingHandler(words,(_,a)=>{if(a.DataObject.GetData(DataFormats.UnicodeText) is string t){a.DataObject=new DataObject(DataFormats.UnicodeText,t);a.FormatToApply=DataFormats.UnicodeText;}else a.CancelCommand();});
   wordsFrame=new Grid{Width=e.W,Height=e.H,RenderTransformOrigin=Shade.Middle,RenderTransform=new RotateTransform(e.Rotation),Background=Brushes.Transparent};wordsFrame.Children.Add(words);wordsFrame.MouseLeftButtonDown+=(_,x)=>{words?.Focus();x.Handled=true;};Canvas.SetLeft(wordsFrame,Current.At.X+e.X);Canvas.SetTop(wordsFrame,Current.At.Y+e.Y);PanelBase.SetZIndex(wordsFrame,60);world.Children.Add(wordsFrame);
   Refresh();words.Focus();words.CaretPosition=words.Document.ContentEnd;
   if(at is Point p){words.UpdateLayout();var q=Spin(p,Mid(e),-e.Rotation);var inside=wordsFrame.TranslatePoint(new(q.X-e.X,q.Y-e.Y),words);if(words.GetPositionFromPoint(inside,true) is TextPointer caret)words.CaretPosition=caret;}
   WallHelp("Type away. Tab goes to the next slide, Ctrl+Enter splits this one, Esc is done.");
  }
  internal void EndWords(){
   if(words==null)return;var box=words;bool touched=wordsTouched;var c=wordsCue;words=null;world.Children.Remove(wordsFrame);wordsFrame=null;wordsTouched=false;
   var e=Song.Cues.FirstOrDefault(x=>x.Id==c)?.Visual.Elements.FirstOrDefault(x=>x.Id==wordsId);
   if(touched&&e!=null){var (text,styles)=VisualEditor.Read(e,box,wordsScale);if(text.Length>20000)throw new InvalidOperationException("These words are too long for one object.");if(e.Value.Replace("\r\n","\n")!=text||!(e.TextStyles??[]).SequenceEqual(styles)){pending=WallEdits.With(Song,c,With_(Song.Cues.Single(x=>x.Id==c).Visual,e with{Value=text,TextStyles=styles.Length==0?null:styles,Chords=text==e.Value?e.Chords:ChordSong.Remap(e.Value,text,e.Chords)}));pendingSay="Changed words";Settle();}}
   Refresh();WallHelp("Drag to move, click to type, right-click for every tool.");
  }
  /// <summary>Tab walks through the words of the whole song without touching the mouse.</summary>
  internal void NextWords(int by){
   var here=SceneNow.Elements.Where(WallEdits.Words).Select(e=>e.Id).ToList();int at=pick is Guid p?here.IndexOf(p):-1;if(words!=null&&at+by>=0&&at+by<here.Count){BeginWords(here[at+by],null);return;}
   if(words==null&&here.Count>0&&Near){BeginWords(by>0?here[0]:here[^1],null);return;}EndWords();var o=WallEdits.Order(Now).Select(x=>x.Cue).ToArray();int i=Array.FindIndex(o,c=>c.Id==cue)+(Near?by:0);while(i>=0&&i<o.Length&&!o[i].Visual.Elements.Any(WallEdits.Words))i+=by;if(i<0||i>=o.Length){Tell_(by>0?"That was the last slide.":"That was the first slide.");Focus();return;}
   Open(o[i].Id);var there=SceneNow.Elements.Where(WallEdits.Words).ToArray();BeginWords(by>0?there[0].Id:there[^1].Id,null);
  }
  /// <summary>Everything after the cursor goes to a new slide with the same look.</summary>
  internal void SplitHere(){
   if(words==null)return;int at=new TextRange(words.Document.ContentStart,words.CaretPosition).Text.Replace("\r\n","\n").Length;var id=wordsId;EndWords();var home=CueNow;int index=home.Visual.Elements.Where(WallEdits.Words).ToList().FindIndex(e=>e.Id==id);var (a,b)=WallEdits.Split(home.Visual.Elements.Single(e=>e.Id==id),Math.Min(at,WallEdits.Plain(home.Visual.Elements.Single(e=>e.Id==id)).Value.Length));
   var made=WallEdits.Twin(home,home.Name.Length>190?home.Name:home.Name+" cont.",true);var box=made.Visual.Elements.Where(WallEdits.Words).ElementAt(index);made=made with{Visual=With_(made.Visual,box with{Value=b.Value,Chords=b.Chords,TextStyles=b.TextStyles})};Keep(WallEdits.Insert(WallEdits.With(Song,home.Id,With_(home.Visual,a)),home.Id,made),"Split a slide",made.Id);pick=null;Crisp();Open(made.Id);BeginWords(box.Id,null);words!.CaretPosition=words.Document.ContentStart;
  }
  // ---- Style ------------------------------------------------------------------------------------
  /// <summary>With letters highlighted only those change. Otherwise the whole object does.</summary>
  internal void Flip(string kind){
   if(Letters_){var s=words!.Selection;wordsTouched=true;if(kind=="Bold")s.ApplyPropertyValue(TextElement.FontWeightProperty,s.GetPropertyValue(TextElement.FontWeightProperty) is FontWeight w&&w.ToOpenTypeWeight()>=600?FontWeights.Normal:FontWeights.Bold);else if(kind=="Italic")s.ApplyPropertyValue(TextElement.FontStyleProperty,s.GetPropertyValue(TextElement.FontStyleProperty) is FontStyle f&&f!=FontStyles.Normal?FontStyles.Normal:FontStyles.Italic);else{var now=s.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection??[];s.ApplyPropertyValue(Inline.TextDecorationsProperty,VisualEditor.Lines(!now.Any(x=>x.Location==TextDecorationLocation.Underline),now.Any(x=>x.Location==TextDecorationLocation.Strikethrough)));}return;}
   EndWords();Settle();if(Picked is not{Type:ShapeType.Text})throw new InvalidOperationException("Click some words first.");Shape(e=>kind switch{"Bold"=>e with{Bold=!e.Bold},"Italic"=>e with{Italic=!e.Italic},_=>e with{Decoration=Deco(e) with{Underline=!Deco(e).Underline}}},kind);Settle();
  }
  static Decoration Deco(Element e)=>e.Decoration??new();
  void Paint_(string hex){if(Letters_){wordsTouched=true;words!.Selection.ApplyPropertyValue(TextElement.ForegroundProperty,VisualEditor.Ink(hex));return;}EndWords();Shape(e=>e with{Color=hex,GradientEnd=null,TextStyles=NoColor(e.TextStyles)},"Color");}
  static TextStyleSpan[]? NoColor(TextStyleSpan[]? s){if(s==null)return null;var left=RichText.Compact(s.Select(x=>x with{Style=x.Style with{Color=null}}));return left.Length==0?null:left;}
  void Resize_(Func<double,double> to){if(Letters_){wordsTouched=true;var now=words!.Selection.GetPropertyValue(TextElement.FontSizeProperty) is double d?d/wordsScale:Picked!.Size;words.Selection.ApplyPropertyValue(TextElement.FontSizeProperty,Math.Clamp(Math.Round(to(now)),10,500)*wordsScale);return;}EndWords();Shape(e=>e with{Size=Math.Clamp(Math.Round(to(e.Value==""?e.Size:Math.Min(e.Size,Surface.FittedSize(e)))),10,500)},"Size");}
  void Face_(string name){if(Letters_){wordsTouched=true;words!.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty,new FontFamily(name));return;}EndWords();Shape(e=>e with{Font=name},"Font");}
  // ---- What is drawn over the slides --------------------------------------------------------------
  sealed class Marks:DrawnElement{
   readonly WallEditor w;internal Marks(WallEditor w){this.w=w;IsHitTestVisible=false;}
   static readonly Typeface face=new(Ui.Display,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
   protected override void OnRender(DrawingContext d){
    double u=1/w.scale;var ink=new Pen(Ui.Sky,1.5*u);
    // Keep group names readable as the wall zooms. Use the same group dot as the slide list.
    double labelSize=Math.Min(144,18*u);
    if(!w.fitted)foreach(var (name,tone,place,_) in w.parts){
     var t=new FormattedText(name,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,labelSize,Ui.Text,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=Math.Max(100,place.Width-labelSize),MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
     double mid=place.Y+Head-26*u;
     mid=Math.Max(place.Y+Head*.5,mid);
     d.DrawEllipse(tone,null,new Point(place.X+labelSize*.28,mid),labelSize*.25,labelSize*.25);
     d.DrawText(t,new Point(place.X+labelSize*.92,mid-t.Height*.5));
    }
    if(w.bar is var (a,b))d.DrawLine(new Pen(Ui.Sky,Math.Max(4*u,10)){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},a,b);if(!w.Near&&w.hold!=Hold.Line||!w.cards.ContainsKey(w.cue))return;
    if(w.hold==Hold.Line&&w.moved){var t=new FormattedText(w.carried,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,16*u,Brushes.White,1);d.DrawRoundedRectangle(Ui.Blue,null,new Rect(w.carriedAt.X+14*u,w.carriedAt.Y+10*u,t.Width+18*u,t.Height+10*u),5*u,5*u);d.DrawText(t,new Point(w.carriedAt.X+23*u,w.carriedAt.Y+15*u));}
    var at=w.Current.At;d.PushTransform(new TranslateTransform(at.X,at.Y));
    if(w.stroke.Count>1){var g=new StreamGeometry();using(var c=g.Open()){c.BeginFigure(new(w.stroke[0].X,w.stroke[0].Y),false,false);c.PolyLineTo(w.stroke.Skip(1).Select(p=>new Point(p.X,p.Y)).ToArray(),true,true);}d.DrawGeometry(null,new Pen(VisualEditor.Ink(w.drawColor),w.drawWidth){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},g);}
    foreach(var (upright,x) in w.guides)d.DrawLine(new Pen(Ui.Sky,1.5*u),upright?new(x,-40):new(-40,x),upright?new(x,SH+40):new(SW+40,x));
    foreach(var e in w.SceneNow.Elements)if(!e.Hidden&&e.Type==ShapeType.Text&&e.Value==""&&e.Id!=(w.words==null?null:w.wordsId)){var t=new FormattedText(T("Type here"),System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,Math.Min(e.Size,e.H*.6),new SolidColorBrush(Color.FromArgb(110,255,255,255)),1){MaxTextWidth=e.W,TextAlignment=TextAlignment.Center,MaxLineCount=1};d.DrawRectangle(null,new Pen(new SolidColorBrush(Color.FromArgb(90,255,255,255)),1.5*u){DashStyle=DashStyles.Dash},Box(e));d.DrawText(t,new Point(e.X,e.Y+(e.H-t.Height)/2));}
    if(w.hover is Guid h&&h!=w.pick&&w.hold==Hold.None&&w.SceneNow.Elements.FirstOrDefault(e=>e.Id==h) is Element o)outline(o,new Pen(Ui.Sky,1.5*u));
    if(w.Picked is Element e_){
     outline(e_,ink);if(w.words==null&&!e_.Locked&&w.hold!=Hold.Line){d.DrawLine(ink,Knob(e_,0,-1),w.TurnKnob(e_));void dot(Point p,double r,Brush fill)=>d.DrawEllipse(fill,ink,p,r*u,r*u);foreach(var (x,y) in Corners)dot(Knob(e_,x,y),x!=0&&y!=0?6:4,Brushes.White);dot(w.TurnKnob(e_),6,Brushes.White);
      foreach(var (p,_) in w.LineGrips()){d.DrawRoundedRectangle(Ui.Lift,new Pen(Ui.Sky,1.2*u),new Rect(p.X-7*u,p.Y-11*u,14*u,22*u),4*u,4*u);for(int i=-1;i<=1;i++)d.DrawLine(new Pen(Ui.Sky,1.4*u),new(p.X-3.5*u,p.Y+i*4*u),new(p.X+3.5*u,p.Y+i*4*u));}}}
    d.Pop();
    void outline(Element e,Pen pen){d.PushTransform(new RotateTransform(e.Rotation,e.X+e.W/2,e.Y+e.H/2));d.DrawRectangle(null,pen,Box(e));d.Pop();}
   }
  }
 }
}
