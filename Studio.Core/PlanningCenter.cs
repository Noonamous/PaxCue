using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
namespace Studio.Core;
public sealed record PcoChoice(string Id,string Name);
public sealed record PcoHelper(string Name,string Position,string Team);
public sealed record PcoItem(string Title,string Kind,int Seconds,string Notes,string[] Sequence,string Ccli,string Author,string Copyright,string Lyrics,string Key);
/// <summary>Reads service plans from a Planning Center account with a personal access token the owner types. Read only; the token stays in memory.</summary>
public sealed class PlanningCenter:IDisposable{
 readonly HttpClient http;readonly Uri root;
 public PlanningCenter(string id,string secret,Uri? address=null,HttpMessageHandler? handler=null){
  if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(secret)||id.Contains(':')||(id+secret).Any(char.IsControl))throw new InvalidDataException("Enter the application ID and secret from Planning Center.");root=address??new("https://api.planningcenteronline.com/services/v2/");if(root.Scheme!="https"&&!root.IsLoopback)throw new InvalidDataException("Planning Center needs a secure address.");
  http=new(handler??new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=8_000_000};http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(id.Trim()+":"+secret.Trim())));http.DefaultRequestHeaders.UserAgent.ParseAdd("PresenterStudio/1.0");
 }
 async Task<List<(JsonElement Data,Dictionary<string,JsonElement> Included)>> All(string path,CancellationToken cancel){
  var list=new List<(JsonElement,Dictionary<string,JsonElement>)>();var next=new Uri(root,path);
  for(int page=0;page<20;page++){
   using var r=await http.GetAsync(next,cancel);if(r.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)throw new IOException("Planning Center did not accept that ID and secret.");if(r.StatusCode==(HttpStatusCode)429)throw new IOException("Planning Center asks for a pause. Try again in a minute.");if(!r.IsSuccessStatusCode)throw new IOException("Planning Center answered with error "+(int)r.StatusCode+".");
   using var doc=JsonDocument.Parse(await r.Content.ReadAsStringAsync(cancel));var j=doc.RootElement.Clone();var inc=new Dictionary<string,JsonElement>();if(j.TryGetProperty("included",out var i)&&i.ValueKind==JsonValueKind.Array)foreach(var x in i.EnumerateArray())inc[S(x,"type")+"/"+S(x,"id")]=x;
   if(j.TryGetProperty("data",out var d)&&d.ValueKind==JsonValueKind.Array)foreach(var x in d.EnumerateArray())list.Add((x,inc));
   if(!j.TryGetProperty("links",out var l)||l.ValueKind!=JsonValueKind.Object||S(l,"next") is not {Length:>0} n)break;var to=new Uri(root,n);if(to.Host!=root.Host||to.Scheme!=root.Scheme||to.Port!=root.Port)throw new IOException("Planning Center pointed to another address, so reading stopped.");next=to;
  }return list;
 }
 static string S(JsonElement e,string name)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(name,out var v)?v.ValueKind switch{JsonValueKind.String=>v.GetString()??"",JsonValueKind.Number=>v.GetRawText(),_=>""}:"";
 static JsonElement A(JsonElement e)=>e.TryGetProperty("attributes",out var a)?a:default;
 static string Id(string id)=>id.Length is >0 and <=30&&id.All(char.IsAsciiLetterOrDigit)?id:throw new InvalidDataException("Unexpected Planning Center identifier.");
 public async Task<PcoChoice[]> ServiceTypes(CancellationToken c=default)=>(await All("service_types?per_page=100",c)).Select(x=>new PcoChoice(S(x.Data,"id"),S(A(x.Data),"name"))).ToArray();
 public async Task<PcoChoice[]> Plans(string type,CancellationToken c=default)=>(await All($"service_types/{Id(type)}/plans?filter=future&order=sort_date&per_page=25",c)).Select(x=>new PcoChoice(S(x.Data,"id"),(S(A(x.Data),"dates")+"  "+S(A(x.Data),"title")).Trim())).ToArray();
 public async Task<PcoItem[]> Items(string type,string plan,CancellationToken c=default){
  JsonElement? rel(JsonElement e,Dictionary<string,JsonElement> inc,string name)=>e.TryGetProperty("relationships",out var r)&&r.TryGetProperty(name,out var x)&&x.TryGetProperty("data",out var d)&&d.ValueKind==JsonValueKind.Object&&inc.TryGetValue(S(d,"type")+"/"+S(d,"id"),out var found)?A(found):null;
  string[] array(JsonElement? e,string name)=>e is {ValueKind:JsonValueKind.Object} x&&x.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.Array?v.EnumerateArray().Where(i=>i.ValueKind==JsonValueKind.String).Select(i=>i.GetString()!).ToArray():[];
  return (await All($"service_types/{Id(type)}/plans/{Id(plan)}/items?include=song,arrangement,key&per_page=100",c)).OrderBy(x=>int.TryParse(S(A(x.Data),"sequence"),out var n)?n:0).Select(x=>{var a=A(x.Data);var song=rel(x.Data,x.Included,"song");var arr=rel(x.Data,x.Included,"arrangement");string s(JsonElement? e,string n)=>e is JsonElement v?S(v,n):"";var order=array(a,"custom_arrangement_sequence");if(order.Length==0)order=array(arr,"sequence");
   return new PcoItem(S(a,"title"),S(a,"item_type"),int.TryParse(S(a,"length"),out var len)?Math.Clamp(len,0,86400):0,S(a,"description"),order,s(song,"ccli_number"),s(song,"author"),s(song,"copyright"),s(arr,"lyrics"),S(a,"key_name"));}).Where(i=>i.Title.Trim()!="").ToArray();
 }
 /// <summary>Who is on a plan: name, position and team. Contact details are not read.</summary>
 public async Task<PcoHelper[]> Helpers(string type,string plan,CancellationToken c=default)=>(await All($"service_types/{Id(type)}/plans/{Id(plan)}/team_members?include=team&per_page=100",c)).Select(x=>{string team="";if(x.Data.TryGetProperty("relationships",out var r)&&r.TryGetProperty("team",out var t)&&t.TryGetProperty("data",out var d)&&d.ValueKind==JsonValueKind.Object&&x.Included.TryGetValue(S(d,"type")+"/"+S(d,"id"),out var found))team=S(A(found),"name");return new PcoHelper(S(A(x.Data),"name").Trim(),S(A(x.Data),"team_position_name").Trim(),team.Trim());}).Where(h=>h.Name!="").ToArray();

 /// <summary>The same table the service-plan importer reads, so matching and review work exactly as they do for a file.</summary>
 public static string Outline(IEnumerable<PcoItem> items){
  static string clean(string s)=>System.Text.RegularExpressions.Regex.Replace(s,@"\s+"," ").Trim();var b=new StringBuilder("Section\tTitle\tCCLI\tSequence\tNotes\tLength\n");string section="";
  foreach(var i in items){if(i.Kind=="header"){section=clean(i.Title);b.Append(section).Append("\t\t\t\t\t\n");continue;}b.AppendJoin('\t',"",clean(i.Title),clean(i.Ccli),string.Join("|",i.Sequence.Select(x=>clean(x).Replace("|"," "))),clean(i.Notes),i.Seconds>0?$"{i.Seconds/60}:{i.Seconds%60:00}":"").Append('\n');}return b.ToString();
 }
 /// <summary>Songs in the plan that the library does not have and that came with words.</summary>
 public static Presentation[] MissingSongs(Workspace d,IEnumerable<PcoItem> items)=>items.Where(i=>i.Kind=="song"&&i.Lyrics.Trim()!=""&&ServiceImport.Review(d,[new(1,i.Title,i.Ccli)])[0].Status==PlanStatus.Missing).DistinctBy(i=>LibraryMaintenance.TitleKey(i.Title)).Select(i=>SongText.Build(i.Title,i.Lyrics,2,new(Author:i.Author,Copyright:i.Copyright,Ccli:i.Ccli,Key:i.Key))).ToArray();
 public void Dispose()=>http.Dispose();
}
