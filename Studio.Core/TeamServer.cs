using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Studio.Core;
/// <summary>The volunteer page. It listens only on an address the operator picked on a private network, only while switched on, and answers only to a person's own private link.</summary>
public sealed class TeamServer:IDisposable{
 public const int StandardPort=49330;const int BiggestFile=60_000_000;
 readonly TcpListener listener;readonly IPAddress bind;readonly CancellationTokenSource stop=new();readonly SemaphoreSlim slots=new(24);readonly Func<string,string,JsonElement,Task<(int Code,object Body)>> handle;readonly Func<string,string,Task<string?>> file;
 public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;public string Url=>"http://"+bind+":"+Port+"/";public string Link(string code)=>Url+"#"+code;
 public TeamServer(IPAddress address,int port,Func<string,string,JsonElement,Task<(int Code,object Body)>> handle,Func<string,string,Task<string?>> file){if(!RemoteScope.AllowedBind(address))throw new InvalidDataException("Choose an address on this computer or your private network.");bind=address;this.handle=handle;this.file=file;listener=new(address,port);listener.Start(16);_=Task.Run(Loop);}
 async Task Loop(){while(!stop.IsCancellationRequested)try{var c=await listener.AcceptTcpClientAsync(stop.Token);if(!slots.Wait(0)){c.Dispose();continue;}_=Task.Run(async()=>{try{using(c)await Serve(c);}catch{}finally{slots.Release();}});}catch{if(stop.IsCancellationRequested)break;await Task.Delay(50);}}
 async Task Serve(TcpClient c){
  using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);limit.CancelAfter(TimeSpan.FromSeconds(6));using var s=c.GetStream();var head=new List<byte>();var one=new byte[1];while(true){if(head.Count>8192||await s.ReadAsync(one,limit.Token)==0)return;head.Add(one[0]);if(head.Count>=4&&head[^1]==10&&head[^2]==13&&head[^3]==10&&head[^4]==13)break;}
  var lines=Encoding.ASCII.GetString(head.ToArray()).Split("\r\n",StringSplitOptions.RemoveEmptyEntries);var req=lines.Length>0?lines[0].Split(' '):[];if(req.Length!=3)return;var h=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(var l in lines.Skip(1)){int i=l.IndexOf(':');if(i<=0||!h.TryAdd(l[..i],l[(i+1)..].Trim()))return;}
  if(h.GetValueOrDefault("Host")!=bind+":"+Port||h.ContainsKey("Transfer-Encoding"))return;var origin=h.GetValueOrDefault("Origin");if(origin!=null&&origin!=Url.TrimEnd('/'))return;var code=h.GetValueOrDefault("X-Volunteer")??"";
  async Task send(int status,string type,byte[] body,string csp="default-src 'none'"){var pre=Encoding.ASCII.GetBytes($"HTTP/1.1 {status} {(status==200?"OK":"No")}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nConnection: close\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: {csp}\r\n\r\n");await s.WriteAsync(pre,limit.Token);await s.WriteAsync(body,limit.Token);}
  Task json(int status,object o)=>send(status,"application/json",JsonSerializer.SerializeToUtf8Bytes(o));
  if(req[0]=="GET"&&req[1]=="/"){var nonce=Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));await send(200,"text/html; charset=utf-8",Encoding.UTF8.GetBytes(OperatorWeb.Volunteer(Page).Replace("__NONCE__",nonce)),$"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'unsafe-inline'; connect-src 'self'; media-src blob:; img-src blob:; frame-ancestors 'none'; base-uri 'none'; form-action 'none'");return;}
  // The request is read to its end before any answer, or the phone could see a broken connection instead of the reason.
  byte[] body=[];if(req[0]=="POST"){if(!int.TryParse(h.GetValueOrDefault("Content-Length"),out int n)||n is <2 or >4096)return;body=new byte[n];await s.ReadExactlyAsync(body,limit.Token);}
  if(code.Length!=32){await json(403,new{Message="This link is not valid. Ask for a new one."});return;}
  if(req[0]=="GET"&&req[1].StartsWith("/file/")){var place=await file(code,req[1][6..]).WaitAsync(limit.Token);if(place==null||!File.Exists(place)||new FileInfo(place).Length>BiggestFile){await json(404,new{Message="That file is not available."});return;}limit.CancelAfter(TimeSpan.FromMinutes(5));await send(200,SongFiles.Type(place),await File.ReadAllBytesAsync(place,limit.Token));return;}
  if(req[0]=="POST"&&req[1].StartsWith("/do/")){JsonElement b;try{b=JsonDocument.Parse(body).RootElement;if(b.ValueKind!=JsonValueKind.Object)throw new JsonException();}catch(JsonException){await json(400,new{Message="Bad request."});return;}var (status,reply)=await handle(code,req[1][4..],b).WaitAsync(limit.Token);await json(status,reply);return;}
  await json(404,new{Message="Not found."});
 }
 public void Dispose(){stop.Cancel();listener.Stop();}
 const string Page="""
<!doctype html>
<html lang="en"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="referrer" content="no-referrer"><title>My schedule</title>
<style>
:root{color-scheme:dark;--base:#12161b;--panel:#1d2229;--field:#0e1116;--control:#303742;--text:#eef2f7;--muted:#b6c1d0;--line:#404956;--accent:#9fc8ff;--live:#f4a453;--error:#fc9488}
*{box-sizing:border-box;min-width:0}
[hidden]{display:none!important}
body{margin:0 auto;max-width:1160px;padding:clamp(14px,3vw,36px);font:16px/1.45 "Segoe UI Variable Text","Segoe UI",system-ui,sans-serif;background:var(--base);color:var(--text);overflow-wrap:anywhere}
h1,h2,h3,p,ul{margin:0}
h1{font-size:clamp(22px,3vw,28px)}
h2{font-size:20px;line-height:1.3}
h3{font-size:16px;margin:22px 0 8px}
button,input{font:inherit;min-height:44px;padding:9px 12px;border-radius:5px;color:var(--text);border:1px solid var(--line)}
input{display:block;width:100%;max-width:100%;font-size:16px;background:var(--field)}
input[type=date]{padding-inline:7px}
label{font-size:14px;display:grid;gap:5px;color:var(--muted)}
button{cursor:pointer;background:var(--control);border-color:transparent;touch-action:manipulation}
button:hover{background:#3c4757}
button:active{background:#263141}
button:disabled{color:var(--muted);background:var(--panel);cursor:default}
button:focus-visible,input:focus-visible,summary:focus-visible,a:focus-visible,pre:focus-visible{outline:3px solid var(--accent);outline-offset:2px}
.primary{background:#265fcc;color:white}
.primary:hover{background:#316cdf}
a,.link{color:var(--accent)}
.link{background:transparent;padding-inline:8px}
.link:hover{background:var(--panel)}
header,.row,.assignment,.line,.when,.facts,.frame,.choice{display:flex;align-items:center;gap:8px;flex-wrap:wrap}
header,.assignment,.line{justify-content:space-between}
header{gap:4px 18px}
header .row{gap:8px 16px}
#hi,.muted,.facts,.when,.status,.note,.problem{color:var(--muted);font-size:15px}
#say{min-height:26px;font-size:15px;color:var(--accent);margin-top:4px}
#network{position:sticky;top:0;z-index:1;padding:10px 0;background:var(--base);color:var(--error)}
#say.error,.error,.Declined,.problem{color:var(--error)}
#live{margin:14px 0 24px;padding:16px 20px;background:var(--panel);border-radius:6px}
#live{display:grid;align-items:center;grid-template-columns:1fr auto;gap:4px 24px}
#live .when{margin:0;color:var(--live);font-variant-numeric:tabular-nums;grid-row:1;grid-column:2;justify-content:flex-end}
#live .current{grid-row:1;grid-column:1}
#live .current,#live .upcoming{display:flex;align-items:baseline;gap:10px}
#live .current span,#live .upcoming span{width:40px;flex:none;font-size:15px;color:var(--live)}
#live .upcoming span{color:var(--muted)}
#live .upcoming{grid-column:1/-1}
.times{display:grid;gap:4px;margin-top:6px}
.when{font-variant-numeric:tabular-nums}
.times .when{margin:0}
.times time{font-weight:600;color:var(--text)}

#live .when strong{color:var(--text)}
#pace:empty{display:none}
#layout{display:grid;align-items:start;gap:32px}
article{padding-bottom:24px}.item,.entry{font-variant-numeric:tabular-nums}
article+article{padding-top:24px;border-top:1px solid var(--line)}
.when{margin-top:6px;gap:4px 16px}
.note{white-space:pre-wrap;margin-top:8px}
.assignment{margin-top:14px;gap:8px 18px}
.role{display:grid;gap:2px;flex:1 1 155px}
.role strong{font-weight:600}
.status{font-weight:600}
.Accepted{color:#84d4ad}
.Waiting{color:var(--live)}
.reason{display:grid;gap:8px;margin-top:12px}
.choice{gap:8px}
.problem{max-width:100%}
.entry{border-top:1px solid #303741}
.entry:last-child{border-bottom:1px solid #303741}
summary{cursor:pointer}
summary,.item{padding:11px 0;min-height:46px}
summary::marker{color:var(--accent)}
summary:hover{background:var(--panel)}
.frame{display:inline-flex;vertical-align:middle;width:calc(100% - 24px);gap:6px 12px}
.item{padding-left:18px}.item .frame{width:100%}
.frame strong{flex:1 1 140px;font-weight:600}
.frame time,.facts{font-variant-numeric:tabular-nums}
.facts{gap:4px 14px}
.info{padding-bottom:14px}
.info .facts{margin-top:6px}
pre{font:15px/1.45 "Cascadia Mono",Consolas,ui-monospace,monospace;white-space:pre;overflow:auto;background:var(--field);padding:14px;margin:12px 0 0;border-radius:5px;scrollbar-width:thin;scrollbar-color:var(--line) var(--field)}
.files{display:grid;gap:10px;margin-top:10px}
.files a{display:block;width:fit-content;padding:10px 0;text-underline-offset:4px}
.files button{justify-self:start}
.files .error:empty{display:none}
audio{width:100%;display:block;margin:8px 0}
.practice .row{margin-top:6px}
.practice button{font-size:15px}
ul{padding:0;list-style:none;display:grid;gap:4px;grid-template-columns:repeat(auto-fit,minmax(min(100%,190px),1fr))}
#availability{scroll-margin-top:50px}
#away .line{padding:6px 0}
#away .line span{flex:1 1 150px}
form{display:grid;gap:12px;margin-top:14px}
.dates{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,148px),1fr));gap:12px}
#formStatus{font-size:15px}
#formStatus:empty{display:none}
@media(min-width:880px){#layout{grid-template-columns:minmax(0,1fr) minmax(320px,32%);gap:clamp(32px,5vw,72px)}#jump{display:none}}
@media(max-width:520px){#live{padding:12px 14px;grid-template-columns:minmax(0,1fr);gap:6px}#live .when{grid-column:1;grid-row:3;justify-content:flex-start;padding-left:50px}.choice{width:100%}.choice button{flex:1 1 auto}.frame strong{flex-basis:60%}.frame .facts{margin-left:0}#jump{padding-inline:0}#layout{gap:18px}}
@media(forced-colors:active){button{border-color:ButtonText}}
</style></head>
<body>
<header><h1>My schedule</h1><div class="row"><span id="hi"></span><button id="jump" class="link" hidden>Days away</button></div></header>
<p id="say" role="status">Loading schedule…</p>
<div id="network" role="alert" hidden></div>
<main id="page" hidden>
 <section id="live" aria-label="Live service" hidden>
  <div class="current"><span>Now</span><h2 id="now"></h2></div>
  <div class="when"><strong id="elapsed"></strong><span id="pace"></span></div>
  <div class="upcoming" id="nextItem"><span>Next</span><p id="next"></p></div>
 </section>
 <div id="layout">
  <div>
   <div id="list"></div>
   <button class="link" id="more" hidden>Show more services</button>
  </div>
  <section id="availability" tabindex="-1">
   <h2>Days away</h2>
   <div id="away"></div>
   <button id="moreAway" class="link" hidden>Show more dates</button>
   <form id="dates">
    <div class="dates">
     <label>First day<input id="from" type="date" required></label>
     <label>Last day (optional)<input id="to" type="date" aria-describedby="formStatus"></label>
    </div>
    <label>Reason (optional)<input id="why" maxlength="300"></label>
    <button id="add" class="mutation">Add days away</button>
    <p id="formStatus" role="status"></p>
   </form>
  </section>
 </div>
</main>
<script nonce="__NONCE__">
const $=id=>document.getElementById(id);
const code=location.hash.slice(1),services=new Map(),resources=new Set();
let version=0,stopped=false,loaded=false,online=false,saving=false,reading=false;
let schedule=null,awayKey='',serviceLimit=6,awayLimit=8;
function text(e,value){value=value||'';if(e.textContent!==value)e.textContent=value;}
function el(tag,value,kind){const e=document.createElement(tag);if(value)text(e,value);if(kind)e.className=kind;return e;}
function button(label,run,kind){
 const b=el('button',label,kind);b.type='button';b.onclick=run;return b;
}
function tell(value,error=false){
 text($('say'),value);$('say').className=error?'error':'';
}
function setAccess(){
 const locked=saving||!online;
 for(const b of document.querySelectorAll('.mutation'))if(b.disabled!==locked)b.disabled=locked;
 $('page').ariaBusy=String(saving);
}
function disconnect(message){
 online=false;$('network').hidden=false;text($('network'),message);live(null);setAccess();
}
function revoke(message){
 stopped=true;version++;loaded=online=false;schedule=null;
 for(const audio of document.querySelectorAll('audio'))audio.pause();
 for(const url of resources)URL.revokeObjectURL(url);resources.clear();
 $('page').hidden=$('jump').hidden=$('network').hidden=true;
 $('list').replaceChildren();$('away').replaceChildren();services.clear();$('dates').reset();
 for(const id of ['hi','formStatus','network'])text($(id),'');
 live(null);tell(message,true);
}
function current(){return !stopped&&location.hash.slice(1)===code;}
function timed(ms){
 if(typeof AbortSignal.timeout==='function')return AbortSignal.timeout(ms);
 const controller=new AbortController();setTimeout(()=>controller.abort(),ms);return controller.signal;
}
async function ask(what,body={}){
 const request=await fetch('/do/'+what,{method:'POST',headers:{'X-Volunteer':code,'Content-Type':'application/json'},body:JSON.stringify(body),cache:'no-store',signal:timed(7000)});
 if(request.status===403){revoke('This link is no longer valid. Ask for a new link.');return null;}
 const data=await request.json();
 if(!request.ok)throw Object.assign(Error(data.Message||'Unable to save the change.'),{declined:true});
 return data;
}
async function act(what,body,done,local){
 if(saving||!online||!current())return false;
 saving=true;version++;setAccess();tell(local?'':'Saving…');
 if(local){text(local,'Saving…');local.className='';}
 try{
  const data=await ask(what,body);if(!current()||!data)return false;
  draw(data);
  if(local?.isConnected)text(local,done);else tell(done);
  return true;
 }catch(e){
  if(!current())return false;
  const message=e.declined?e.message:'Save not confirmed. Check your schedule before trying again.';
  if(!e.declined)disconnect('Connection lost. Reconnecting…');
  if(local?.isConnected){text(local,message);local.className='error';}
  else tell(message,true);
  return false;
 }finally{saving=false;setAccess();}
}
function clock(seconds){
 const n=Math.max(0,Math.floor(seconds||0));
 return Math.floor(n/60)+':'+String(n%60).padStart(2,'0');
}
function live(n){
 $('live').hidden=!n;
 text($('now'),n?.Title);text($('next'),n?.Next);$('nextItem').hidden=!n?.Next;
 text($('elapsed'),n?clock(n.Seconds)+(n.Planned?' of '+clock(n.Planned):''):'');
 const delta=n?.BehindSeconds||0;
 text($('pace'),Math.abs(delta)>=30?Math.round(Math.abs(delta)/60)+' min '+(delta>0?'behind':'ahead'):'');
}

async function fileUrl(f,owner){
 const r=await fetch('/file/'+f.Id,{headers:{'X-Volunteer':code},cache:'no-store',signal:timed(300000)});
 if(r.status===403){revoke('This link is no longer valid. Ask for a new link.');return;}
 if(!r.ok)throw Error('File unavailable. Ask the service lead for an updated copy.');
 const blob=await r.blob();
 if(!current()||!owner.isConnected)return;
 const url=URL.createObjectURL(blob);resources.add(url);return url;
}
function release(url){if(resources.delete(url))URL.revokeObjectURL(url);}
function player(f){
 const d=el('div',null,'practice'),audio=el('audio'),error=el('p',null,'muted');
 let start=null,stop=null,url=null;
 const controls=el('div'),row=el('div',null,'row'),loop=el('div',null,'row'),status=el('span','','muted');
 audio.controls=true;audio.preload='none';audio.preservesPitch=true;controls.hidden=true;error.role='status';
 const load=button('Load '+f.Name,async()=>{
  load.disabled=true;error.className='muted';text(error,'Loading audio…');
  try{
   url=await fileUrl(f,d);if(!url)return;
   audio.src=url;load.hidden=true;controls.hidden=false;text(error,'');
   try{await audio.play();}catch(e){if(e.name==='NotAllowedError')text(error,'Press play to start.');}
  }catch{if(current()){error.className='error';text(error,'Audio unavailable. Try loading the file again.');}}
  finally{load.disabled=false;}
 });
 audio.addEventListener('error',()=>{
  if(!url)return;
  release(url);url=null;start=stop=null;load.hidden=false;controls.hidden=true;
  error.className='error';text(error,'This browser cannot play the file. Ask for another version.');
 });
 const slower=button('Slower',()=>rate(-.1)),faster=button('Faster',()=>rate(.1));
 const markStart=button('Set loop start',()=>{start=audio.currentTime;stop=null;update();});
 const markEnd=button('Set loop end',()=>{if(start===null||audio.currentTime<=start+.5)return;stop=audio.currentTime;audio.currentTime=start;update();});
 const clear=button('Clear loop',()=>{start=stop=null;update();});
 function rate(step){audio.playbackRate=Math.min(1.5,Math.max(.5,Math.round((audio.playbackRate+step)*10)/10));update();}
 function update(){
  slower.disabled=audio.playbackRate<=.5;faster.disabled=audio.playbackRate>=1.5;
  clear.hidden=start===null;markEnd.disabled=start===null||audio.currentTime<=start+.5;
  text(status,Math.round(audio.playbackRate*100)+'% speed'+(start===null?'':stop===null?'   Loop starts at '+clock(start):'   Loop '+clock(start)+' to '+clock(stop)));
 }
 audio.ontimeupdate=()=>{if(stop!==null&&audio.currentTime>=stop)audio.currentTime=start;update();};
 audio.onratechange=update;
 row.append(slower,faster,status);loop.append(markStart,markEnd,clear);
 controls.append(el('strong',f.Name),audio,row,loop);d.append(load,error,controls);update();return d;
}
function attachment(f){
 if(f.Kind==='sound')return player(f);
 if(f.Kind==='link'){
  if(!/^https:\/\//i.test(f.Link))return el('span','Link unavailable','muted');
  const a=el('a',f.Name);a.href=f.Link;a.target='_blank';a.rel='noopener noreferrer';return a;
 }
 const d=el('div'),error=el('p',null,'error');error.role='status';
 const open=button('Open '+f.Name,async()=>{
  const tab=window.open('','_blank');if(tab)tab.opener=null;
  open.disabled=true;text(error,'');
  try{
   const url=await fileUrl(f,d);if(!url){tab?.close();return;}
   if(tab)tab.location.replace(url);else location.href=url;
   setTimeout(()=>release(url),60000);
  }catch{tab?.close();text(error,'File unavailable. Ask the service lead for an updated copy.');}
  finally{open.disabled=false;}
 });
 d.append(open,error);return d;
}
function assignment(s,r){
 const d=el('div'),line=el('div',null,'assignment'),name=el('div',null,'role'),choice=el('div',null,'choice');
 const status=el('span',{Waiting:'Awaiting reply',Accepted:'Accepted',Declined:'Declined'}[r.Status],'status '+r.Status);
 const message=el('p');message.role='status';
 name.append(el('strong',r.Position),el('span',r.Team,'muted'));line.append(name,status,choice);d.append(line,message);
 const reply=(yes,reason='')=>act('reply',{service:s.Id,role:r.Id,yes,reason},yes?'Role accepted.':'Role declined.',message);
 if(r.Status!=='Accepted'){
  const accept=button('Accept',()=>reply(true),'mutation accept');accept.ariaLabel='Accept '+r.Position+' for '+s.Name;choice.append(accept);
 }
 if(r.Status!=='Declined'){
  const form=el('div',null,'reason'),label=el('label','Reason (optional)'),reason=el('input'),actions=el('div',null,'row');
  form.hidden=true;reason.maxLength=300;reason.dataset.draft=r.Id;label.append(reason);
  const decline=button('Decline',()=>{form.hidden=false;choice.hidden=true;reason.focus();},'mutation');
  decline.ariaLabel='Decline '+r.Position+' for '+s.Name;
  const cancel=()=>{form.hidden=true;choice.hidden=false;reason.value='';text(message,'');decline.focus();};
  actions.append(button('Confirm decline',()=>reply(false,reason.value),'mutation'),button('Cancel',cancel,'mutation'));
  form.addEventListener('keydown',e=>{if(e.key==='Escape'&&!saving)cancel();});
  form.append(label,actions);choice.append(decline);d.append(form);
 }
 return d;
}
function opening(s,o){
 const d=el('div'),line=el('div',null,'assignment'),name=el('div',null,'role'),note=el('p');note.role='status';
 name.append(el('strong',o.Name),el('span',o.Team,'muted'));line.append(name);
 if(o.Problem)line.append(el('span',o.Problem,'problem'));
 else{
  const sign=button('Sign up',()=>act('signup',{service:s.Id,position:o.Position},'Signed up for '+o.Name+'.',note),'mutation');
  sign.ariaLabel='Sign up for '+o.Name+' at '+s.Name;line.append(sign);
 }
 d.append(line,note);return d;
}
function item(i){
 const extra=!!(i.Notes.length||i.Bpm||i.Meter||i.SongNotes||i.Files.length||i.Chart.trim());
 const d=el(extra?'details':'div',null,'entry'),label=el(extra?'summary':'div',null,extra?'':'item');
 d.dataset.item=i.Id;
 const frame=el('span',null,'frame'),facts=el('span',null,'facts');
 if(i.Time)frame.append(el('time',i.Time));
 frame.append(el('strong',i.Title));
 for(const value of [i.Key?'Key '+i.Key:'',i.Leader,i.Length])if(value)facts.append(el('span',value));
 if(facts.childElementCount)frame.append(facts);label.append(frame);d.append(label);
 if(!extra)return d;
 const info=el('div',null,'info');
 for(const note of i.Notes)info.append(el('p',note,'note'));
 if(i.Bpm||i.Meter){
  const tempo=el('div',null,'facts');
  if(i.Bpm)tempo.append(el('span',i.Bpm+' BPM'));if(i.Meter)tempo.append(el('span',i.Meter));
  info.append(tempo);
 }
 if(i.SongNotes)info.append(el('p',i.SongNotes,'note'));
 if(i.Files.length){
  const files=el('div',null,'files');for(const f of i.Files)files.append(attachment(f));info.append(files);
 }
 if(i.Chart.trim()){
  const chart=el('pre',i.Chart);chart.tabIndex=0;chart.ariaLabel='Chart for '+i.Title;info.append(chart);
 }
 d.append(info);return d;
}
function service(s){
 const article=el('article');article.tabIndex=-1;article.append(el('h2',s.Name));
 const times=el('div',null,'times');
 // The service date appears once. Rehearsals on another day keep their full date.
 times.append(el('span',s.Date,'muted'));
 const prefix=s.Date+', ';
 for(const line of s.Times){
  const t=line.startsWith(prefix)?line.slice(prefix.length):line;
  const at=t.indexOf('  '),row=el('div',null,'when');
  row.append(el('time',at<0?t:t.slice(0,at)));
  if(at>=0)row.append(el('span',t.slice(at+2).trim()));
  times.append(row);
 }
 article.append(times);
 for(const n of s.Notes)article.append(el('p',n,'note'));
 for(const r of s.Roles)article.append(assignment(s,r));
 if(s.Open.length)article.append(el('h3','Open roles'));
 for(const o of s.Open)article.append(opening(s,o));
 if(s.Items.length){
  article.append(el('h3','Order of service'));
  let section='';
  for(const i of s.Items){
   if(i.Section&&i.Section!==section&&i.Section!==i.Title)article.append(el('h3',i.Section,'muted'));
   section=i.Section;article.append(item(i));
  }
 }
 if(s.Serving.length){
  const team=el('ul',null,'muted');for(const person of s.Serving)team.append(el('li',person));
  article.append(el('h3','Serving'),team);
 }
 return article;
}

function retire(article){
 for(const a of article.querySelectorAll('audio')){
  if(!a.src)continue;
  a.pause();release(a.src);a.removeAttribute('src');
 }
 article.remove();
}
function updateServices(){
 const list=$('list'),visible=schedule.Services.slice(0,serviceLimit);
 const ids=new Set(visible.map(s=>s.Id));
 for(const [id,old] of services)if(!ids.has(id)){retire(old.article);services.delete(id);}
 $('more').hidden=visible.length===schedule.Services.length;
 if(!visible.length){
  if(list.firstElementChild?.id!=='empty'){
   const empty=el('p','No upcoming services.','muted');empty.id='empty';list.replaceChildren(empty);
  }
  return;
 }
 $('empty')?.remove();
 for(const [position,s] of visible.entries()){
  const old=services.get(s.Id),signature=JSON.stringify(s);
  let article=old?.article;
  if(old?.signature!==signature){
   article=service(s);
   if(old){
    // Preserve expanded entries and a pending reason across background schedule edits.
    const opened=new Set([...old.article.querySelectorAll('details[open]')].map(e=>e.dataset.item));
    for(const d of article.querySelectorAll('details'))d.open=opened.has(d.dataset.item);
    const drafts=new Map([...old.article.querySelectorAll('.reason:not([hidden]) input')].map(e=>[e.dataset.draft,e.value]));
    for(const input of article.querySelectorAll('[data-draft]'))if(drafts.has(input.dataset.draft)){
     input.value=drafts.get(input.dataset.draft);input.closest('.reason').hidden=false;
     input.closest('.reason').parentElement.querySelector('.choice').hidden=true;
    }
    const prior=old.article.contains(document.activeElement)?document.activeElement:null;
    retire(old.article);
    if(prior)requestAnimationFrame(()=>{
     const keep=[...article.querySelectorAll('input[data-draft]')].find(e=>prior.dataset.draft&&e.dataset.draft===prior.dataset.draft);
     (keep||article).focus({preventScroll:true});
    });
   }
   services.set(s.Id,{article,signature});
  }
  if(list.children[position]!==article)list.insertBefore(article,list.children[position]||null);
 }
 const first=list.querySelector('.Waiting + .choice:not([hidden]) .accept');
 for(const b of list.querySelectorAll('.accept'))b.classList.toggle('primary',b===first);
}
function updateAway(){
 const shown=schedule.Away.slice(0,awayLimit),signature=JSON.stringify(shown);
 $('moreAway').hidden=shown.length===schedule.Away.length;
 if(awayKey===signature)return;
 awayKey=signature;
 const list=$('away');list.replaceChildren();
 for(const a of shown){
  const row=el('div',null,'line');
  const remove=button('Remove',async()=>{
   if(await act('back',{away:a.Id},'Removed days away.',$('formStatus')))$('availability').focus({preventScroll:true});
  },'mutation link');
  remove.ariaLabel='Remove '+a.Text;row.append(el('span',a.Text),remove);list.append(row);
 }
}
function draw(data){
 if(!current())return;
 schedule=data;online=true;loaded=true;$('network').hidden=true;$('page').hidden=$('jump').hidden=false;
 text($('hi'),data.Name);live(data.Live);updateServices();updateAway();setAccess();
}
$('jump').onclick=()=>{$('availability').focus();$('availability').scrollIntoView({block:'start'});};
$('more').onclick=()=>{
 const first=serviceLimit;serviceLimit+=6;updateServices();setAccess();$('list').children[first]?.focus();
};
$('moreAway').onclick=()=>{
 const first=awayLimit;awayLimit+=8;updateAway();setAccess();$('away').children[first]?.querySelector('button').focus();
};
const rangeWarning='Choose a last day on or after the first day.';
function correctRange(){
 const from=$('from').value,last=$('to').value,status=$('formStatus');
 if(last&&from&&last<from)return;
 if(status.textContent===rangeWarning){text(status,'');status.className='';}
 $('to').removeAttribute('aria-invalid');
}
for(const id of ['from','to'])$(id).addEventListener('input',correctRange);
$('dates').addEventListener('submit',async e=>{
 e.preventDefault();if(saving||!online)return;
 const from=$('from').value,last=$('to').value,reason=$('why').value;
 if(last&&last<from){
  text($('formStatus'),rangeWarning);$('to').setAttribute('aria-invalid','true');$('formStatus').className='error';$('to').focus();return;
 }
 const ok=await act('away',{from,to:last||from,reason},'Days away saved.',$('formStatus'));
 // Never discard an unsaved correction, including edits made during the request.
 if(ok&&$('from').value===from&&$('to').value===last&&$('why').value===reason)$('dates').reset();
});
async function tick(){
 if(stopped||reading||saving||!current())return;
 reading=true;const start=version;
 try{
  const data=await ask('me');
  if(start!==version||!current()||!data)return;
  if(!loaded)tell('');
  draw(data);
 }catch(e){
  if(start!==version||!current())return;
  if(!loaded)tell('');
  disconnect(e.declined?e.message:'The church computer is offline. Reconnecting…');
 }finally{reading=false;}
}
window.addEventListener('hashchange',()=>{revoke('Opening the new link…');location.reload();});
document.addEventListener('visibilitychange',()=>{if(!document.hidden)tick();});
async function poll(){await tick();if(!stopped)setTimeout(poll,document.hidden?15000:4000);}
if(/^[a-f0-9]{32}$/i.test(code))poll();else revoke('Open the private link from your service lead.');
</script></body></html>
""";
}
