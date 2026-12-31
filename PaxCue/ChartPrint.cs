using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
/// <summary>Charts on paper: one column when it fits, otherwise two even ones, and never a part split when it can be kept whole.</summary>
static class ChartPages{
 sealed record Block(string Name,List<ChartRow> Rows,double Head,double Size){public double Height=>Head+Rows.Sum(r=>r.Height+Size*.16)+Size*.75;}
 static Block[] Blocks(ChartDoc d,Guid[] order,string how,bool full,double size,double width){
  var by=d.Sections.ToDictionary(s=>s.Id);var seen=new HashSet<Guid>();bool capo=how=="Capo"&&d.Capo>0;return order.Select(id=>{var s=by[id];bool brief=!seen.Add(id)&&!full;return new Block(s.Name+(brief?"  ("+Ui.T("as before")+")":""),brief?[]:s.Lines.Select(l=>d.Line(l,capo,how=="Numbers")).SelectMany(l=>ChartPaint.Rows(l,size,width,ChartInk.Paper)).ToList(),size*1.5,size);}).ToArray();
 }
 /// <summary>Fills columns in order. A part moves whole to the next column unless it is taller than one.</summary>
 static List<List<Block>> Flow(IEnumerable<Block> blocks,double height){
  var columns=new List<List<Block>>{new()};double used=0;
  foreach(var whole in blocks){var b=whole;
   while(true){
    if(used+b.Height<=height+.5){columns[^1].Add(b);used+=b.Height;break;}
    if(b.Height<=height&&used>0){columns.Add([]);used=0;continue;}
    int n=0;double h=b.Head;while(n<b.Rows.Count&&used+h+b.Rows[n].Height+b.Size*.16<=height){h+=b.Rows[n].Height+b.Size*.16;n++;}
    if(n==0){if(used>0){columns.Add([]);used=0;continue;}n=Math.Max(1,Math.Min(1,b.Rows.Count));if(b.Rows.Count==0){columns[^1].Add(b);used+=b.Height;break;}}
    columns[^1].Add(b with{Rows=b.Rows.GetRange(0,n)});b=b with{Rows=b.Rows.GetRange(n,b.Rows.Count-n)};columns.Add([]);used=0;if(b.Rows.Count==0)break;
   }
  }
  return columns;
 }
 internal static List<DrawingVisual> Make(Presentation p,Guid[] order,string how,bool full,Size paper,double margin=48){
  var d=SongCharts.Open(p);var m=p.Metadata??new SongMetadata();double w=paper.Width-margin*2,gap=28;var ink=ChartInk.Paper;var credit=string.Join("   ·   ",new[]{m.Copyright,m.Publisher,m.Ccli==""?"":"CCLI Song # "+m.Ccli}.Where(x=>x!=""));
  FormattedText wrap(string s,double size,Brush b,bool bold,double max){var t=bold?ChartPaint.Strong(s,size,b):ChartPaint.Regular(s,size,b);t.MaxTextWidth=max;return t;}
  var foot=credit==""?null:wrap(credit,8.5,ink.Bar,false,w-70);if(foot!=null)foot.MaxLineCount=3;var name=wrap(p.Title,23,ink.Word,true,w-190);var by=string.Join("   ·   ",new[]{m.Artist!=""?m.Artist:m.Author,d.Tempo==""?"":d.Tempo+" BPM",d.Meter}.Where(x=>x!=""));var line=by==""?null:wrap(by,11,ink.Bar,false,w-190);
  double top=margin+name.Height+(line?.Height??0)+14,bottom=paper.Height-margin-Math.Max(14,foot?.Height??0)-8,room=bottom-top,later=bottom-margin-26;List<List<Block>> columns=[];int across=1;double size=13;
  bool one(double s){size=s;across=1;columns=Flow(Blocks(d,order,how,full,s,w),room);return columns.Count==1;}bool two(double s){size=s;across=2;columns=Flow(Blocks(d,order,how,full,s,(w-gap)/2),room);return columns.Count<=2;}
  if(!one(15)&&!one(14)&&!two(14)&&!two(13)&&!two(12)&&!two(11)&&!two(10.5)){
   size=12;across=2;var blocks=Blocks(d,order,how,full,size,(w-gap)/2);
   // The first page is shorter because of its heading, so it is filled first and the rest follows.
   var tries=Flow(blocks,room);columns=tries.Count<=2?tries:Flow(blocks,Math.Min(room,later));
  }
  // Evens out the two columns of the last page.
  if(across==2){int start=(columns.Count-1)/2*2;var last=columns.Skip(start).SelectMany(c=>c).ToList();double lo=0,hi=room;if(last.Count>1){for(int i=0;i<14;i++){double mid=(lo+hi)/2;if(last.All(b=>b.Height<=mid)&&Flow(last,mid).Count<=2)hi=mid;else lo=mid;}var even=Flow(last,hi);if(even.Count<=2)columns=[..columns.Take(start),..even];}}
  var pages=new List<DrawingVisual>();int total=Math.Max(1,(columns.Count+across-1)/across);
  for(int n=0;n<total;n++){
   var v=new DrawingVisual();using(var dc=v.RenderOpen()){
    dc.DrawRectangle(Brushes.White,null,new Rect(paper));double y=margin;
    if(n==0){dc.DrawText(name,new Point(margin,y));if(line!=null)dc.DrawText(line,new Point(margin,y+name.Height));var key=d.Target==""?"":Ui.T("Key")+" "+d.Target;var big=ChartPaint.Strong(key,18,ink.Chord);dc.DrawText(big,new Point(paper.Width-margin-big.Width,y+4));if(d.Capo>0&&d.Target!=""){var c=ChartPaint.Regular($"Capo {d.Capo}, "+string.Format(Ui.T("Play {0}"),d.Shape),11,ink.Word);dc.DrawText(c,new Point(paper.Width-margin-c.Width,y+30));}y=top;}
    else{var again=ChartPaint.Strong(p.Title,11,ink.Bar);dc.DrawText(again,new Point(margin,y));y+=26;}
    for(int c=0;c<across&&n*across+c<columns.Count;c++){double x=margin+c*((w-gap)/2+gap),at=y;foreach(var b in columns[n*across+c]){dc.DrawText(ChartPaint.Strong(b.Name.ToUpper(System.Globalization.CultureInfo.CurrentCulture),b.Size*.78,ink.Bar),new Point(x,at));at+=b.Head;foreach(var r in b.Rows){r.Draw(dc,x,at);at+=r.Height+b.Size*.16;}at+=b.Size*.75;}}
    if(foot!=null)dc.DrawText(foot,new Point(margin,paper.Height-margin-foot.Height));if(total>1){var t=ChartPaint.Regular($"{n+1} / {total}",9,ink.Bar);dc.DrawText(t,new Point(paper.Width-margin-t.Width,paper.Height-margin-t.Height));}
   }
   pages.Add(v);
  }
  return pages;
 }
 internal static BitmapSource Picture(DrawingVisual page,Size paper,double dots){var b=new RenderTargetBitmap((int)Math.Round(paper.Width*dots/96),(int)Math.Round(paper.Height*dots/96),dots,dots,PixelFormats.Pbgra32);b.Render(page);b.Freeze();return b;}
 internal static byte[] Pdf(IEnumerable<DrawingVisual> pages,Size paper){
  var made=pages.Select(p=>{var b=Picture(p,paper,200);var j=new JpegBitmapEncoder{QualityLevel=93};j.Frames.Add(BitmapFrame.Create(b));using var s=new MemoryStream();j.Save(s);return new RasterPdf.Page(s.ToArray(),b.PixelWidth,b.PixelHeight);}).ToArray();using var pdf=new MemoryStream();RasterPdf.Write(pdf,made);return pdf.ToArray();
 }
#if !MAC
 internal sealed class Sheets(List<DrawingVisual> pages,Size paper):DocumentPaginator{public override bool IsPageCountValid=>true;public override int PageCount=>pages.Count;public override Size PageSize{get;set;}=paper;public override IDocumentPaginatorSource Source=>null!;public override DocumentPage GetPage(int n)=>new(pages[n],PageSize,new Rect(PageSize),new Rect(PageSize));}
#endif
}
public partial class MainWindow{
 Window? chartPagesWindow;
 void ChartPagesPanel(Presentation song,Guid[] order,(Presentation Song,Guid[] Order)[] set,string reading,bool service){
  var panel=new DockPanel{Margin=new Thickness(18)};
  var w=Dialog("Chart pages",panel,892,812);
  chartPagesWindow=w;
  w.Closed+=(_,_)=>chartPagesWindow=null;
  var side=new StackPanel();
  var options=new Border{
   Width=264,Padding=new Thickness(16),Margin=new Thickness(20,0,0,0),
   CornerRadius=new CornerRadius(14),Background=Ui.Panel,VerticalAlignment=VerticalAlignment.Top,
   Child=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false}
  };
  DockPanel.SetDock(options,Dock.Right);
  panel.Children.Add(options);
  var title=Ui.Words("Page setup",20,Ui.Text,true);
  title.Margin=new Thickness(0,0,0,12);
  side.Children.Add(title);
  var preview=new DockPanel();
  panel.Children.Add(preview);
  var one=new RadioButton{Content=T("This song"),IsChecked=true,Foreground=TextMain,Margin=new Thickness(0,0,0,6)};var all=new RadioButton{Content=T("Every song in the service"),Foreground=TextMain,Margin=new Thickness(0,0,0,12),IsEnabled=service&&set.Length>1};if(all.IsEnabled){side.Children.Add(one);side.Children.Add(all);}
  side.Children.Add(Label("Read as"));string[] ways=["Chords","Capo","Numbers"];var how=new ComboBox{ItemsSource=new[]{T("Chords"),T("Capo chords"),T("Numbers")},SelectedIndex=Math.Max(0,Array.IndexOf(ways,reading))};System.Windows.Automation.AutomationProperties.SetName(how,"Read as");side.Children.Add(how);
  side.Children.Add(Label("Paper"));bool metric=System.Globalization.RegionInfo.CurrentRegion.IsMetric;var size=new ComboBox{ItemsSource=new[]{"Letter","A4"},SelectedIndex=metric?1:0};System.Windows.Automation.AutomationProperties.SetName(size,"Paper");side.Children.Add(size);
  var full=new CheckBox{Content=T("Write repeated parts in full"),Foreground=TextMain,Margin=new Thickness(0,14,0,14)};side.Children.Add(full);var face=new Image{MaxHeight=Math.Clamp(SystemParameters.WorkArea.Height-120,220,708),Stretch=Stretch.Uniform};System.Windows.Automation.AutomationProperties.SetName(face,T("Chart pages"));var frame=new Border{Child=face,Background=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
  int page=0;List<DrawingVisual> pages=[];Size paper()=>size.SelectedIndex==0?new(816,1056):new(793.7,1122.5);List<DrawingVisual> make(Size s)=>(all.IsChecked==true?set:[(song,order)]).SelectMany(x=>ChartPages.Make(x.Song,x.Order,ways[how.SelectedIndex],full.IsChecked==true,s)).ToList();
  var where=Small("",12);where.HorizontalAlignment=HorizontalAlignment.Center;where.Margin=new Thickness(8,0,8,0);
  var turn=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,10,0,0)};
  Action<int>? movePage=null;
  var back=IconButton("\uE76B","Previous page",()=>movePage?.Invoke(-1));var forward=IconButton("\uE76C","Next page",()=>movePage?.Invoke(1));
  movePage=by=>show(page+by);
  turn.Children.Add(back);turn.Children.Add(where);turn.Children.Add(forward);DockPanel.SetDock(turn,Dock.Bottom);preview.Children.Add(turn);preview.Children.Add(frame);
  // Turning a page should render one existing page. Only layout or selection changes repaginate the service.
  void show(int index){
   if(pages.Count==0){face.Source=null;where.Text="";turn.Visibility=Visibility.Collapsed;return;}
   page=Math.Clamp(index,0,pages.Count-1);
   // Draw the same page at the current display's resolution. Avoid rasterising
   // the preview and then downsampling it a second time at fractional DPI.
   face.Source=new DrawingImage(pages[page].Drawing);
   where.Text=string.Format(T("Page {0} of {1}"),page+1,pages.Count);
   turn.Visibility=pages.Count>1?Visibility.Visible:Visibility.Collapsed;
   back.IsEnabled=page>0;forward.IsEnabled=page+1<pages.Count;
  }
  void draw(){pages=make(paper());show(page);}
  foreach(var r in new[]{one,all})r.Checked+=(_,_)=>{page=0;draw();};how.SelectionChanged+=(_,_)=>draw();size.SelectionChanged+=(_,_)=>draw();full.Click+=(_,_)=>draw();draw();
  var print=Primary(Btn("Print…",()=>{if(!SystemDesk.Print(make,song.Title,paper()))return;w.Close();state.Text="Sent to the printer.";}));print.Margin=new Thickness(0,0,0,6);side.Children.Add(print);
  side.Children.Add(Btn("Save as PDF…",()=>{var f=new SaveFileDialog{Filter="PDF document|*.pdf",FileName=string.Concat((all.IsChecked==true?doc.Playlists.Single(p=>p.Id==playlist).Name:song.Title).Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'-':c))+".pdf"};if(f.ShowDialog(w)!=true)return;File.WriteAllBytes(f.FileName,ChartPages.Pdf(pages,paper()));w.Close();state.Text="Saved "+Path.GetFileName(f.FileName)+".";}));
  if(verify)w.Show();else w.ShowDialog();
 }
}
