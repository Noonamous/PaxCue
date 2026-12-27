using System.Globalization;
using System.Text;
namespace Studio.Core;
/// <summary>Reads the words and letter styles of rich text without any help from the operating system. Both versions of the
/// app use it, so a file looks the same on each. The tests hold it against the reader that is built into Windows.</summary>
public static class RtfText{
 /// <summary>Size is in points. A paragraph that names no side has none. A color of null is the reader's own default.</summary>
 public sealed record Run(string Text,string Font,double Points,string? Color,bool Bold,bool Italic,bool Underline,bool Strike);
 public sealed record Paragraph(string? Align,Run[] Runs);
 record struct Face(int Font,double Points,int Color,bool Bold,bool Italic,bool Under,bool Strike,int Skip,bool Hidden);
 record struct State(Face Face,string? Align,string Where);
 static readonly HashSet<string> Ignored=new(StringComparer.Ordinal){"stylesheet","info","pict","header","headerl","headerr","headerf","footer","footerl","footerr","footerf","footnote","object","generator","listtable","listoverridetable","revtbl","themedata","datastore","filetbl","xe","tc","rxe","fldinst","bkmkstart","bkmkend","nonshppict"};
 const int Deepest=200;
 public static Paragraph[] Read(byte[] data){
  ArgumentNullException.ThrowIfNull(data);Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);int start=0;while(start<data.Length&&(data[start]<=32||data[start]is 0xEF or 0xBB or 0xBF))start++;
  if(data.Length-start<5||Encoding.ASCII.GetString(data,start,5)!="{\\rtf")throw new ArgumentException("This is not rich text.");
  var fonts=new Dictionary<int,(string Name,int Page)>();var colors=new List<string?>();var stack=new Stack<State>();var now=new State(new(-1,12,0,false,false,false,false,1,false),null,"");
  int first=0,page=1252,skip=0,fontAt=0;int red=0,green=0,blue=0;bool colored=false;var fontName=new StringBuilder();int fontPage=0;
  var done=new List<Paragraph>();var runs=new List<Run>();var text=new StringBuilder();Face shown=now.Face;string? side=null;var bytes=new List<byte>();
  Encoding coder(){int p=now.Face.Font>=0&&fonts.TryGetValue(now.Face.Font,out var f)&&f.Page>0?f.Page:now.Face.Font<0&&fonts.TryGetValue(first,out var g)&&g.Page>0?g.Page:page;try{return Encoding.GetEncoding(p);}catch(Exception e) when(e is ArgumentException or NotSupportedException){return Encoding.Latin1;}}
  void flush(){if(bytes.Count==0)return;var s=coder().GetString(bytes.ToArray());bytes.Clear();put(s);}
  void close(){if(text.Length==0)return;var f=shown;runs.Add(new(text.ToString(),fonts.TryGetValue(f.Font<0?first:f.Font,out var n)&&n.Name!=""?n.Name:"Times New Roman",f.Points,f.Color>0&&f.Color<colors.Count?colors[f.Color]:null,f.Bold,f.Italic,f.Under,f.Strike));text.Clear();}
  void put(string s){
   if(now.Where=="fonttbl"){foreach(char c in s){if(c==';'){fonts[fontAt]=(fontName.ToString().Trim(),fontPage);fontName.Clear();}else fontName.Append(c);}return;}
   if(now.Where=="colortbl"){foreach(char c in s)if(c==';'){colors.Add(colored?$"#FF{red:X2}{green:X2}{blue:X2}":null);red=green=blue=0;colored=false;}return;}
   if(now.Where!=""||now.Face.Hidden)return;if(shown!=now.Face){close();shown=now.Face;}side=now.Align;text.Append(s);
  }
  void paragraph(bool last=false){close();done.Add(new(last?side:now.Align,runs.ToArray()));runs.Clear();}
  void letter(byte b){if(skip>0){skip--;return;}bytes.Add(b);}
  int i=start;while(i<data.Length){
   byte b=data[i++];
   if(b=='{'){flush();skip=0;if(stack.Count>=Deepest)throw new ArgumentException("This rich text is nested too deeply.");stack.Push(now);continue;}
   if(b=='}'){flush();skip=0;if(stack.Count==0)break;now=stack.Pop();if(stack.Count==0)break;continue;}
   if(b is (byte)'\r' or (byte)'\n')continue;
   if(b!='\\'){letter(b);continue;}
   if(i>=data.Length)break;char k=(char)data[i++];
   if(k=='\''){if(i+1<data.Length&&int.TryParse(Encoding.ASCII.GetString(data,i,2),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out int hex)){i+=2;letter((byte)hex);}continue;}
   if(!char.IsAsciiLetter(k)){
    switch(k){case '\\' or '{' or '}':letter((byte)k);break;case '~':flush();put("\u00A0");break;case '_':flush();put("\u2011");break;case '-':break;case '*':flush();now=now with{Where="?"};break;case '\r' or '\n':flush();put("\n");break;}
    continue;
   }
   int from=i-1;while(i<data.Length&&char.IsAsciiLetter((char)data[i]))i++;var word=Encoding.ASCII.GetString(data,from,i-from);int numberFrom=i;if(i<data.Length&&data[i]=='-')i++;int digits=i;while(i<data.Length&&char.IsAsciiDigit((char)data[i]))i++;
   int? n=i>digits&&int.TryParse(Encoding.ASCII.GetString(data,numberFrom,i-numberFrom),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int number)?number:null;if(i==digits)i=numberFrom;if(i<data.Length&&data[i]==' ')i++;
   if(word=="bin"){flush();i=(int)Math.Min(data.Length,i+(long)Math.Max(0,n??0));continue;}
   // Stand-ins that follow a Unicode letter may themselves be words; they count as one letter each.
   flush();var face=now.Face;bool on=n!=0;
   if(now.Where=="?"){if(word is "fonttbl" or "colortbl")now=now with{Where=word};else now=now with{Where="skip"};continue;}
   if(now.Where=="skip")continue;
   switch(word){
    case "fonttbl" or "colortbl":now=now with{Where=word};break;
    case var w when Ignored.Contains(w):now=now with{Where="skip"};break;
    case "ansicpg":page=n is >0?n.Value:1252;break;case "mac":page=10000;break;case "pc":page=437;break;case "pca":page=850;break;case "deff":first=n??0;break;
    case "f":if(now.Where=="fonttbl"){fontAt=n??0;fontPage=0;}else now=now with{Face=face with{Font=n??0}};break;
    case "fcharset":if(now.Where=="fonttbl")fontPage=n switch{77=>10000,128=>932,129=>949,130=>1361,134=>936,136=>950,161=>1253,162=>1254,163=>1258,177=>1255,178=>1256,186=>1257,204=>1251,222=>874,238=>1250,_=>0};break;
    case "red":red=Math.Clamp(n??0,0,255);colored=true;break;case "green":green=Math.Clamp(n??0,0,255);colored=true;break;case "blue":blue=Math.Clamp(n??0,0,255);colored=true;break;
    case "fs":now=now with{Face=face with{Points=n is >0?n.Value/2d:12}};break;case "cf":now=now with{Face=face with{Color=n??0}};break;
    case "b":now=now with{Face=face with{Bold=on}};break;case "i":now=now with{Face=face with{Italic=on}};break;case "ul" or "uld" or "uldb" or "ulw" or "uldash" or "ulwave" or "ulth":now=now with{Face=face with{Under=on}};break;case "ulnone":now=now with{Face=face with{Under=false}};break;case "strike" or "striked":now=now with{Face=face with{Strike=on}};break;case "v":now=now with{Face=face with{Hidden=on}};break;
    case "plain":now=now with{Face=new(-1,12,0,false,false,false,false,face.Skip,false)};break;case "pard":now=now with{Align=null};break;
    case "ql":now=now with{Align="Left"};break;case "qr":now=now with{Align="Right"};break;case "qc":now=now with{Align="Center"};break;case "qj":now=now with{Align="Justify"};break;
    case "par" or "sect" or "page" or "row":if(now.Where=="")paragraph();break;case "line" or "softline":put("\n");break;case "tab" or "cell":put("\t");break;
    case "emdash":put("\u2014");break;case "endash":put("\u2013");break;case "lquote":put("\u2018");break;case "rquote":put("\u2019");break;case "ldblquote":put("\u201C");break;case "rdblquote":put("\u201D");break;case "bullet":put("\u2022");break;case "emspace":put("\u2003");break;case "enspace":put("\u2002");break;case "zwj":put("\u200D");break;case "zwnj":put("\u200C");break;
    case "uc":now=now with{Face=face with{Skip=Math.Clamp(n??1,0,16)}};break;case "u":if(n is int u){put(((char)(ushort)u).ToString());skip=now.Face.Skip;}break;
   }
  }
  flush();if(text.Length>0||runs.Count>0)paragraph(true);return done.ToArray();
 }
}
