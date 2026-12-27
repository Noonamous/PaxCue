using System.Text.RegularExpressions;
namespace Studio.Core;
/// <summary>How verses become slides in the Bible view. Remembered on this computer, never in the show.</summary>
public sealed record BibleStyle(Guid[]? Versions=null,int VersesPerSlide=1,bool Numbers=true,bool Reference=true,bool VersionName=true,string Theme=""){
 public BibleStyle Normalize()=>this with{Versions=(Versions??[]).Distinct().Take(3).ToArray(),VersesPerSlide=Math.Clamp(VersesPerSlide,1,12),Theme=Theme??""};
}
/// <summary>A run of verses in one book, found from what a person types: John 3:16-18, 1 cor 13, Gen 1:31-2:3.</summary>
public sealed record BiblePassage(string Book,Verse[] Verses){
 public const int Most=200;
 static readonly Dictionary<string,string> Short=new(){["jn"]="john",["jhn"]="john",["mt"]="matthew",["mk"]="mark",["mrk"]="mark",["lk"]="luke",["gn"]="genesis",["dt"]="deuteronomy",["lv"]="leviticus",["nm"]="numbers",["jdg"]="judges",["jgs"]="judges",["ps"]="psalms",["psalm"]="psalms",["pr"]="proverbs",["prv"]="proverbs",["sg"]="songofsolomon",["songofsongs"]="songofsolomon",["ezk"]="ezekiel",["dn"]="daniel",["rm"]="romans",["phil"]="philippians",["php"]="philippians",["phm"]="philemon",["phlm"]="philemon",["jas"]="james",["jms"]="james",["rv"]="revelation"};
 static string Key(string book)=>Regex.Replace(book.ToLowerInvariant(),@"[\s.]+","");
 public static string[] Books(BibleVersion v)=>v.Verses.Select(x=>x.Book).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 public static string FindBook(BibleVersion v,string typed){
  var want=Key(typed);var books=Books(v);if(want=="")throw new InvalidDataException("Type a book, such as John 3:16.");
  if(books.FirstOrDefault(b=>Key(b)==want) is string exact)return exact;
  var digits=Regex.Match(want,@"^\d*").Value;if(Short.TryGetValue(want[digits.Length..],out var full)&&books.FirstOrDefault(b=>Key(b)==digits+full||full=="psalms"&&Key(b)=="psalm") is string known)return known;
  var starts=books.Where(b=>Key(b).StartsWith(want,StringComparison.Ordinal)).ToArray();
  return starts.Length==1?starts[0]:throw new InvalidDataException(starts.Length==0?$"{typed.Trim()} is not a book in {v.Name}.":$"Which book: {string.Join(", ",starts.Take(6))}?");
 }
 /// <summary>True when the words look like a place in the Bible and not a phrase to search for.</summary>
 public static bool LooksLikeReference(string typed)=>Regex.IsMatch(typed.Trim(),@"^\d?\s*\p{L}[\p{L}\s.]*\s*\d+(\s*[:.]\s*\d+)?(\s*[-–]\s*\d+(\s*[:.]\s*\d+)?)?$");
 public static BiblePassage Find(BibleVersion v,string typed){
  var m=Regex.Match(typed.Trim(),@"^(\d?\s*\p{L}[\p{L}\s.]*?)\s*(\d+)(?:\s*[:.]\s*(\d+))?(?:\s*[-–]\s*(\d+)(?:\s*[:.]\s*(\d+))?)?$");if(!m.Success)throw new InvalidDataException("Type a reference such as John 3:16-18.");
  int at(int g)=>int.TryParse(m.Groups[g].Value,out var n)&&n>0?n:throw new InvalidDataException("Chapters and verses start at 1.");bool has(int g)=>m.Groups[g].Success;
  var book=FindBook(v,m.Groups[1].Value);int chapter=at(2);var first=(chapter,has(3)?at(3):1);
  // 3:16-18 stays in the chapter, 1:31-2:3 crosses into the next, and 3-4 means whole chapters.
  var last=!has(4)?(chapter,has(3)?at(3):int.MaxValue):has(5)?(at(4),at(5)):has(3)?(chapter,at(4)):(at(4),int.MaxValue);
  if(last.CompareTo(first)<0)throw new InvalidDataException("The passage ends before it starts.");
  var found=Ordered(v,book).Where(x=>(x.Chapter,x.Number).CompareTo(first)>=0&&(x.Chapter,x.Number).CompareTo(last)<=0).ToArray();
  if(found.Length==0)throw new InvalidDataException($"{v.Name} has no {book} {m.Value[m.Groups[1].Length..].Trim()}.");if(found.Length>Most)throw new InvalidDataException($"That is {found.Length} verses. Choose {Most} or fewer.");return new(book,found);
 }
 static IEnumerable<Verse> Ordered(BibleVersion v,string book)=>v.Verses.Where(x=>x.Book.Equals(book,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x.Chapter).ThenBy(x=>x.Number);
 public string Reference=>Name(Book,Verses);
 public static string Name(string book,Verse[] v){var a=v[0];var b=v[^1];return a==b?$"{book} {a.Chapter}:{a.Number}":a.Chapter==b.Chapter?$"{book} {a.Chapter}:{a.Number}-{b.Number}":$"{book} {a.Chapter}:{a.Number}-{b.Chapter}:{b.Number}";}
 /// <summary>The same number of verses after or before this passage, in the same book. Null at either end.</summary>
 public BiblePassage? Beside(BibleVersion v,int direction){
  var all=Ordered(v,Book).ToArray();int first=Array.IndexOf(all,Verses[0]),length=Verses.Length;if(first<0)return null;int start=direction>0?first+length:Math.Max(0,first-length);int end=direction>0?Math.Min(all.Length,start+length):first;return start>=end||start>=all.Length?null:this with{Verses=all[start..end]};
 }
 /// <summary>Slides for one to three translations, matched verse by verse. A verse that a translation leaves out is shown without it.</summary>
 public Cue[] Slides(BibleVersion[] versions,BibleStyle style,Theme? theme=null){
  if(versions.Length is <1 or >3)throw new InvalidDataException("Choose one to three translations.");style=style.Normalize();
  // A translation in another language is matched by the position of the book when both have the same number of books.
  string same(BibleVersion v){var mine=Books(versions[0]);var theirs=Books(v);int at=Array.FindIndex(mine,b=>b.Equals(Book,StringComparison.OrdinalIgnoreCase));return !theirs.Contains(Book,StringComparer.OrdinalIgnoreCase)&&at>=0&&mine.Length==theirs.Length?theirs[at]:FindBook(v,Book);}
  var others=versions.Skip(1).Select(v=>{var book=same(v);return Ordered(v,book).ToDictionary(x=>(x.Chapter,x.Number));}).ToArray();var cues=new List<Cue>();
  foreach(var part in Verses.Chunk(style.VersesPerSlide)){
   var name=Name(Book,part);string text(Func<Verse,Verse?> pick)=>string.Join(" ",part.Select(pick).Where(x=>x!=null).Select(x=>(style.Numbers?x!.Number+" ":"")+x!.Text.Trim()));var words=new List<string>{text(x=>x)};words.AddRange(others.Select(o=>text(x=>o.GetValueOrDefault((x.Chapter,x.Number)))));
   var shown=versions.Zip(words).Where(x=>x.Second!="").ToArray();double space=(style.Reference?800d:890d)/shown.Length;var body=new Scene(name,shown.Select((x,i)=>new Element(Guid.NewGuid(),ShapeType.Text,x.Second,100,80+space*i,1720,space-(shown.Length>1?24:0),"#FFFFFF",shown.Length==1?76:54,"Left")).ToArray(),"#080D16");
   if(theme!=null)body=SceneAuthor.ApplyTheme(body,theme with{Size=shown.Length==1?theme.Size:Math.Min(theme.Size,54)});string color=theme?.Color??"#FFFFFF",font=theme?.Font??"Segoe UI",align=theme?.Align??"Left";var extra=new List<Element>();
   if(style.Reference)extra.Add(new(Guid.NewGuid(),ShapeType.Text,name+(style.VersionName?"  ("+string.Join(", ",shown.Select(x=>x.First.Name))+")":""),100,890,1720,70,color,42,align,.85,font));
   var notice=string.Join("   ",shown.Select(x=>x.First.Copyright).Where(c=>!string.IsNullOrWhiteSpace(c)).Distinct());if(notice!="")extra.Add(new(Guid.NewGuid(),ShapeType.Text,notice,100,980,1720,56,color,22,align,.7,font));
   cues.Add(new(Guid.NewGuid(),name,body with{Elements=[..body.Elements,..extra]},[]));
  }
  return cues.ToArray();
 }
 public static Presentation Save(string title,Cue[] cues){
  if(string.IsNullOrWhiteSpace(title)||cues.Length==0)throw new InvalidDataException("Give the passage a name.");var own=cues.Select(c=>c with{Id=Guid.NewGuid(),Visual=c.Visual with{Elements=ObjectGroups.Copy(c.Visual.Elements)}}).ToArray();return new(Guid.NewGuid(),title.Trim(),own,[new(Guid.NewGuid(),"Scripture","#407991",own.Select(c=>c.Id).ToArray())],[]);
 }
 /// <summary>Slides that can go live without belonging to a playlist.</summary>
 public static Occurrence[] Loose(string title,Cue[] cues){var home=Guid.NewGuid();return cues.Select((c,i)=>new Occurrence(home,home,home,0,i,c.Id,title,"Scripture","#407991",c)).ToArray();}
}
