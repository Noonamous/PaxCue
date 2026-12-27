using System.IO;
using System.Runtime.InteropServices;
using Studio.Core;
namespace PresenterStudio;
/// <summary>The parts of the Mac version's MIDI, serial and file handling that can be checked on any computer.</summary>
static class MacDeviceTests{
 public static void Run(Action<bool,string> need){
  uint[] read(params byte[][] parts){var got=new List<uint>();var s=new MidiStream();foreach(var p in parts)s.Push(p,got.Add);return got.ToArray();}
  need(read([0x90,60,127,0x80,60,0]).SequenceEqual(new uint[]{0x7F3C90,0x003C80}),"MIDI messages in one packet");
  need(read([0x90,60],[100,61,101]).SequenceEqual(new uint[]{0x643C90,0x653D90}),"MIDI split across packets and running status");
  need(read([0xF0,1,2,0xF8,3,0xF7,0xC2,5]).SequenceEqual(new uint[]{0xF8,0x05C2}),"MIDI skips exclusive data and keeps the clock");
  need(read([60,61,0xF1,0x25,9]).SequenceEqual(new uint[]{0x25F1}),"MIDI timecode without running status");
  // Two packets as CoreMIDI lays them out, on Apple silicon (aligned) and Intel (packed).
  foreach(var aligned in new[]{true,false}){
   var b=new List<byte>();b.AddRange(BitConverter.GetBytes(2u));foreach(var data in new byte[][]{[0x90,60,127],[0xB0,7,9]}){b.AddRange(new byte[8]);b.AddRange(BitConverter.GetBytes((ushort)data.Length));b.AddRange(data);if(aligned)while(b.Count%4!=0)b.Add(0);}
   var p=Marshal.AllocHGlobal(b.Count+4);try{Marshal.Copy(b.ToArray(),0,p,b.Count);var got=new List<byte>();MidiPackets.Read(p,aligned,got.AddRange);need(got.SequenceEqual(new byte[]{0x90,60,127,0xB0,7,9}),"MIDI packet list, aligned "+aligned);}finally{Marshal.FreeHGlobal(p);}
  }
  var one=MidiPackets.One(0x7F3C90);need(one[0]==1&&one[12]==3&&one[14]==0x90&&one[15]==60&&one[16]==127&&MidiPackets.One(0x05C2)[12]==2&&MidiPackets.One(0x25F1)[12]==2,"MIDI sent message layout");
  var mac=DeviceGuide.SerialPort("/dev/cu.usbserial-A10:38400,o,8,1");need(mac.Port=="/dev/cu.usbserial-A10"&&MacSerial.Read(mac.Settings)==(38400ul,'o',8,1)&&DeviceGuide.SerialPort("com3:9600,n,7,2").Port=="COM3","serial names on both systems");
  foreach(var bad in new[]{"/dev/../etc/x:9600,n,8,1","/dev/cu.a/b:9600,n,8,1","/dev/disk0:9600,n,8,1"})try{DeviceGuide.SerialPort(bad);need(false,"unsafe serial name accepted "+bad);}catch(InvalidDataException){need(true,"");}
  need(MacSerial.Control(0,'o',8,1)==0xBB00&&MacSerial.Control(0,'n',7,2)==0x8E00,"serial settings bits");
  need(LocalPath.Is(@"C:\a\b.png")&&LocalPath.Is("/Users/a/b.png")&&!LocalPath.Is(@"\\server\b.png")&&!LocalPath.Is("//server/b.png")&&!LocalPath.Is("b.png")&&!LocalPath.Is(@"C:b.png")&&!LocalPath.Is(null),"local paths from both systems");
  need(Workspace.LocalMedia("/Users/a/b.mov")&&!Workspace.LocalMedia("/Users/a/b.exe"),"media from a Mac");
  var elsewhere=OperatingSystem.IsWindows()?"/Users/a/s.presenter.json":@"C:\a\s.presenter.json";need(!SessionPreferences.Local(elsewhere),"the other system's workspace is not opened from here");
  need(!new MediaSearchFolder(Guid.NewGuid(),"All","/").Valid&&!new MediaSearchFolder(Guid.NewGuid(),"All",@"C:\").Valid&&new MediaSearchFolder(Guid.NewGuid(),"Clips","/Users/a/Clips").Valid,"whole drives are not searched");
  Rich(need);
 }
#if MAC
 static void Rich(Action<bool,string> need){}
#else
 /// <summary>Our own rich text reader has to see the same letters and styles as the one built into Windows.</summary>
 static void Rich(Action<bool,string> need){
  static string windows(byte[] rtf){
   var doc=new System.Windows.Documents.FlowDocument();using(var m=new MemoryStream(rtf))new System.Windows.Documents.TextRange(doc.ContentStart,doc.ContentEnd).Load(m,System.Windows.DataFormats.Rtf);var s=new System.Text.StringBuilder();
   void walk(System.Windows.Documents.InlineCollection all,string from=""){foreach(var i in all)if(i is System.Windows.Documents.Run r)foreach(char c in r.Text)Letter(s,c,r.FontFamily.Source,r.FontSize*.75,((System.Windows.Media.SolidColorBrush)r.Foreground).Color.ToString(),r.FontWeight.ToOpenTypeWeight()>=600,r.FontStyle!=System.Windows.FontStyles.Normal,(from+Marks(r)).Contains('u'),(from+Marks(r)).Contains('x'));else if(i is System.Windows.Documents.LineBreak)s.Append("[line]");else if(i is System.Windows.Documents.Span p)walk(p.Inlines,from+Marks(p));}
   foreach(var p in doc.Blocks.OfType<System.Windows.Documents.Paragraph>()){s.Append('<').Append(p.TextAlignment).Append('>');walk(p.Inlines);}return s.ToString();
  }
  static string ours(byte[] rtf){var s=new System.Text.StringBuilder();foreach(var p in RtfText.Read(rtf)){s.Append('<').Append(p.Align??"Justify").Append('>');foreach(var r in p.Runs)foreach(char c in r.Text)if(c=='\n')s.Append("[line]");else Letter(s,c,r.Font,r.Points,r.Color??"#FF000000",r.Bold,r.Italic,r.Underline,r.Strike);}return s.ToString();}
  foreach(var (name,body) in new[]{
   ("plain",@"{\rtf1\ansi\ansicpg1252{\fonttbl{\f0\fnil Arial;}{\f1\froman Georgia;}}{\colortbl;\red255\green255\blue255;\red20\green160\blue90;}\pard\qc\f0\fs96\cf1 Sample text\par one {\b\cf2 two} and \f1\i three\i0\par}"),
   ("lines",@"{\rtf1\ansi{\fonttbl{\f0 Arial;}}\pard\ql\f0\fs40 One\line two\line\ul three\ulnone  \strike four\strike0\par\pard\qr right\tab end\par}"),
   ("letters",@"{\rtf1\ansi\ansicpg1252\uc1{\fonttbl{\f0 Arial;}}\f0\fs50 caf\'e9 \u8212?\u233\'e9 \{ok\} \\ \lquote a\rquote  \ldblquote b\rdblquote \par}"),
   ("no side",@"{\rtf1\ansi{\fonttbl{\f0 Arial;}}\pard\f0\fs50 one\par\pard\qc two\par\pard three\par}"),
   ("nested",@"{\rtf1\ansi\deff0{\fonttbl{\f0 Arial;}}{\stylesheet{\s0 Normal;}}{\info{\title Hidden}}{\*\generator Hidden;}\fs30 a{\b b{\i c}d}e\plain\f0\fs20 f\par}"),
   ("mac","{\\rtf1\\ansi\\ansicpg1252\\cocoartf2639\n{\\fonttbl\\f0\\fswiss\\fcharset0 Helvetica-Bold;}\n{\\colortbl;\\red255\\green255\\blue255;\\red255\\green255\\blue255;}\n{\\*\\expandedcolortbl;;\\cssrgb\\c100000\\c100000\\c100000;}\n\\deftab1680\n\\pard\\pardeftab1680\\pardirnatural\\qc\\partightenfactor0\n\n\\f0\\b\\fs120 \\cf2 Open field\\\nat the gate}")}){
   var data=System.Text.Encoding.ASCII.GetBytes(body);var a=windows(data);var b=ours(data);if(name=="mac"){need(b.StartsWith("<Center>"),"the side of an unfinished last paragraph");b="<Justify>"+b[8..];}need(a==b,"rich text like Windows: "+name+"\nWindows "+a+"\nours    "+b);
  }
  foreach(var bad in new[]{"","plain words","{\\rtf1"+new string('{',5000)})try{RtfText.Read(System.Text.Encoding.ASCII.GetBytes(bad));need(false,"damaged rich text accepted");}catch(ArgumentException){need(true,"");}
 }
 static string Marks(System.Windows.Documents.Inline i)=>string.Concat((i.TextDecorations??[]).Select(x=>x.Location==System.Windows.TextDecorationLocation.Underline?"u":x.Location==System.Windows.TextDecorationLocation.Strikethrough?"x":""));
 static void Letter(System.Text.StringBuilder s,char c,string font,double size,string color,bool b,bool i,bool u,bool x)=>s.Append(c).Append('(').Append(font).Append(' ').Append(Math.Round(size,1).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(' ').Append(color).Append(b?" b":"").Append(i?" i":"").Append(u?" u":"").Append(x?" x":"").Append(')');
#endif
}
