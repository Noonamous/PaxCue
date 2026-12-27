using System.Runtime.CompilerServices;
using System.Text;
namespace Studio.Core;
public sealed record SearchTerm(string? Field,string Text,bool Whole,bool Exclude);
// Plain words keep their original broad meaning (all words, anywhere in the song). Adding a
// field narrows the search: title:grace  ccli:22025  key:G  section:bridge  tag:christmas
// "a phrase" keeps words together, field=value matches the entire field, -word excludes.
public static class LibrarySearch{
 public static readonly string[] Fields=["title","lyrics","author","ccli","key","section","tag","notes"];
 sealed record Index(string All,string Title,string Lyrics,string Author,string Ccli,string Key,string[] Sections,string[] Tags,string Notes);
 // Presentations are immutable values, so text extracted once stays right for that instance.
 static readonly ConditionalWeakTable<Presentation,Index> cache=new();
 static Index For(Presentation p)=>cache.GetValue(p,static p=>{
  var m=p.Metadata;var words=string.Join("\n",p.Cues.SelectMany(c=>c.Visual.Elements.Where(e=>e.Type==ShapeType.Text).Select(e=>e.Value)));
  var all=p.Title+"\n"+(m?.Artist??"")+"\n"+(m?.Ccli??"")+"\n"+(m?.Author??"")+"\n"+string.Join("\n",p.Groups.Select(g=>g.Name))+"\n"+string.Join("\n",p.Cues.Select(c=>c.Name+"\n"+c.Notes+"\n"+string.Join("\n",c.Visual.Elements.Where(e=>e.Type==ShapeType.Text).Select(e=>e.Value))))+"\n"+string.Join("\n",p.Tags??[]);
  return new(all,p.Title,words,(m?.Author??"")+"\n"+(m?.Artist??""),m?.Ccli??"",m?.Key??"",p.Groups.Select(g=>g.Name).ToArray(),p.Tags??[],string.Join("\n",p.Cues.Select(c=>c.Notes)));
 });
 public static SearchTerm[] Parse(string? query){
  var terms=new List<SearchTerm>();var s=query??"";int i=0;
  while(i<s.Length){
   if(char.IsWhiteSpace(s[i])){i++;continue;}
   bool exclude=s[i]=='-'&&i+1<s.Length&&!char.IsWhiteSpace(s[i+1]);if(exclude)i++;
   string? field=null;bool whole=false;int mark=s.IndexOfAny([':','='],i);
   if(mark>i&&Fields.FirstOrDefault(f=>string.Equals(f,s[i..mark],StringComparison.OrdinalIgnoreCase)) is string known){field=known;whole=s[mark]=='=';i=mark+1;}
   var text=new StringBuilder();
   if(i<s.Length&&s[i]=='"'){i++;while(i<s.Length&&s[i]!='"')text.Append(s[i++]);i++;}
   else while(i<s.Length&&!char.IsWhiteSpace(s[i]))text.Append(s[i++]);
   if(text.Length>0)terms.Add(new(field,text.ToString(),whole,exclude));
  }
  return terms.ToArray();
 }
 static bool Test(Index x,SearchTerm t){
  bool one(string v)=>t.Whole?string.Equals(v.Trim(),t.Text.Trim(),StringComparison.OrdinalIgnoreCase):v.Contains(t.Text,StringComparison.OrdinalIgnoreCase);
  return t.Field switch{"title"=>one(x.Title),"lyrics"=>one(x.Lyrics),"author"=>x.Author.Split('\n').Any(one),"ccli"=>one(x.Ccli),"key"=>string.Equals(x.Key,t.Text,StringComparison.OrdinalIgnoreCase),"section"=>x.Sections.Any(one),"tag"=>x.Tags.Any(one),"notes"=>one(x.Notes),_=>x.All.Contains(t.Text,StringComparison.OrdinalIgnoreCase)};
 }
 public static bool Matches(Presentation p,SearchTerm[] terms){if(terms.Length==0)return true;var x=For(p);foreach(var t in terms)if(Test(x,t)==t.Exclude)return false;return true;}
 public static Presentation[] Find(Workspace d,string? query){var terms=Parse(query);return terms.Length==0?d.Library.ToArray():d.Library.Where(p=>Matches(p,terms)).ToArray();}
 /// <summary>The lyric line that made a song match, so near-identical titles can be told apart.</summary>
 public static string Snippet(Presentation p,SearchTerm[] terms){
  foreach(var t in terms.Where(t=>!t.Exclude&&t.Field is null or "lyrics"))foreach(var line in For(p).Lyrics.Split('\n'))if(line.Contains(t.Text,StringComparison.OrdinalIgnoreCase))return line.Trim();return "";
 }
 /// <summary>Writer, CCLI and key: what separates two songs that share a title.</summary>
 public static string Identity(Presentation p){
  var m=p.Metadata;var parts=new[]{string.IsNullOrWhiteSpace(m?.Author)?m?.Artist:m!.Author,string.IsNullOrWhiteSpace(m?.Ccli)?null:"CCLI "+m!.Ccli,string.IsNullOrWhiteSpace(m?.Key)?null:"Key "+m!.Key}.Where(x=>!string.IsNullOrWhiteSpace(x)).ToArray();
  return parts.Length==0?p.Cues.Length+(p.Cues.Length==1?" slide":" slides"):string.Join("  ·  ",parts);
 }
}
