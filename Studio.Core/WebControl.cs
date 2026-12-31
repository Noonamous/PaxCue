using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
namespace Studio.Core;
public sealed class WebControl:IDisposable{
 readonly TcpListener listener;readonly IPAddress bind;readonly CancellationTokenSource stop=new();readonly CancellationToken stopToken;readonly SemaphoreSlim slots=new(8);int disposed;readonly Func<ControlCommand,CancellationToken,Task<ControlReply>> handle;readonly Func<CancellationToken,Task<byte[]>>? picture;
 public string? ScreenToken{get;} public string Token{get;}=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));public string MonitorToken{get;}=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;public string Url=>"http://"+bind+":"+Port+"/";
 public WebControl(Func<ControlCommand,CancellationToken,Task<ControlReply>> handle,IPAddress? address=null,Func<CancellationToken,Task<byte[]>>? picture=null){this.handle=handle;this.picture=picture;ScreenToken=picture!=null?Convert.ToHexString(RandomNumberGenerator.GetBytes(24)):null;bind=address??IPAddress.Loopback;if(!RemoteScope.AllowedBind(bind))throw new ArgumentException("Only loopback or an explicitly selected private IPv4 address is supported.");listener=new TcpListener(bind,0);stopToken=stop.Token;}
 public void Start(){listener.Start(8);_=Loop();}
 async Task Loop(){
  while(!stopToken.IsCancellationRequested)try{var client=await listener.AcceptTcpClientAsync(stopToken);if(!slots.Wait(0)){client.Dispose();continue;}_=Service(client);}
  catch(OperationCanceledException){break;}catch(ObjectDisposedException){break;}catch(SocketException){if(stopToken.IsCancellationRequested)break;}
 }
 async Task Service(TcpClient client){try{using(client)await Serve(client);}catch{}finally{slots.Release();}}
 static readonly string Page="""
<!doctype html>
<html lang="en"><head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="referrer" content="no-referrer">
<title>PaxCue Remote</title>
<style>
:root{color-scheme:dark;--base:#12161b;--panel:#1d2229;--field:#0e1116;--control:#303742;--text:#eef2f7;--muted:#b6c1d0;--line:#404956;--accent:#9fc8ff;--live:#f4a453;--error:#fc9488}
*{box-sizing:border-box;min-width:0}
[hidden]{display:none!important}
body{margin:0 auto;max-width:1440px;padding:clamp(12px,2.3vw,32px);font:16px/1.42 "Segoe UI Variable Text","Segoe UI",system-ui,sans-serif;background:var(--base);color:var(--text);overflow-wrap:anywhere}
h1,h2,p{margin:0}
h1{display:flex;align-items:center;gap:8px;font-size:clamp(17px,2vw,21px);line-height:1.25}
h2,summary{font-size:16px;font-weight:600}
button,input,select{font:inherit;min-height:44px;padding:9px 12px;border-radius:5px;color:var(--text);border:1px solid var(--line)}
input,select{width:100%;background:var(--field)}
button{cursor:pointer;background:var(--control);border-color:transparent;touch-action:manipulation}
button:hover{background:#3c4757}
button:active{background:#263141}
button:disabled{color:var(--muted);background:var(--panel);cursor:default}
button:focus-visible,input:focus-visible,select:focus-visible,summary:focus-visible{outline:3px solid var(--accent);outline-offset:2px}
header,.bar{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap}
header{min-height:44px;margin-bottom:12px}
#badge{color:var(--muted);font-size:14px}
#disconnect,#more{color:var(--accent);background:transparent}
#disconnect:hover,#more:hover{background:var(--panel)}
#connection{max-width:520px;margin:clamp(28px,10vh,120px) auto 0;display:grid;gap:18px}
label{display:grid;gap:6px}
#warning,#status,#feedback,#pictureNote,.meta,label{color:var(--muted);font-size:14px}
label input,label select{font-size:16px}
#warning{line-height:1.55}
#status:empty{display:none}
#status{color:var(--error)}
#picture{display:block;width:100%;margin:auto;aspect-ratio:16/9;object-fit:contain;background:#000}
#pictureNote{margin-top:8px}
#stage{background:var(--field);padding:clamp(14px,2vw,26px);border-radius:6px}
.current,.upcoming{display:flex;gap:14px;align-items:baseline;flex-wrap:wrap}
.current .meta{color:var(--live)}
#program.black,#stageMessage,.caution{color:var(--error)}
#current,#next,#stageMessage,#timers{white-space:pre-wrap}
#current,#next{margin:12px 0;text-align:center;line-height:1.28}
#current{font-size:clamp(22px,3vw,42px);font-weight:600}
#next{font-size:clamp(17px,2.2vw,28px);color:var(--muted);margin-bottom:0}
#upcoming{margin-top:22px;border-top:1px solid var(--line);padding-top:12px}
#stageMessage:not(:empty){font-weight:600;text-align:center;margin-top:14px}
#timers{font-size:16px;font-variant-numeric:tabular-nums;margin-top:16px;color:var(--text)}
#feedback{min-height:24px;margin-top:10px;color:var(--error)}
#transport,.actionPair,#seek,.extrasGroup{display:grid;gap:8px}
#transport{margin-top:12px;grid-template-columns:1fr 1fr}
#transport button{font-weight:600;min-height:48px}
.primary{background:#265fcc;color:white}
.primary:hover{background:#316cdf}
#blackout[aria-pressed=true]{background:#812f2a;color:white}
#seek{grid-template-columns:minmax(0,1fr) auto auto;align-items:end}
#seek input{font-variant-numeric:tabular-nums}
#timerTools{margin-top:14px}
.actionPair{grid-template-columns:1fr 1fr}
#extras{margin-top:16px}
details{border-top:1px solid var(--line)}
summary{cursor:pointer;padding:12px 0}
.extrasGroup{grid-template-columns:repeat(auto-fit,minmax(min(146px,100%),1fr));padding:0 0 14px}
#cueList{margin-top:16px}
#cueList h2{margin:0 0 12px}
#cueList h2:focus-visible{outline:3px solid var(--accent);outline-offset:-3px}
/* Include the external outline and fractional layout rounding in the reveal. */
.cue,#more{scroll-margin-block:8px}
#grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(140px,100%),1fr));gap:8px}
.cue{background:var(--panel);display:grid;gap:4px;align-content:start;text-align:left;border:2px solid transparent;min-height:96px}
.cue .meta{display:flex;align-items:baseline;justify-content:space-between;gap:8px;font-variant-numeric:tabular-nums}
.cue strong{font-weight:600;font-size:15px}
.cue .part{font-size:14px;color:var(--muted)}
.cue:disabled{background:var(--base);border-color:var(--line);cursor:not-allowed}
.cue:disabled .meta{color:var(--muted)}
.live{border-color:var(--live)}
.live .meta,.extrasGroup .live{color:var(--live)}
.selected{border-color:var(--accent)}
.selected .meta{color:var(--accent)}
#more{display:block;margin:10px auto}
@media(min-width:840px){
 /* At the lower edge, a wheel overscroll can resume when Show more extends the page.
    Keep the explicit focus reveal as the only movement after that click. */
 :root:has(#workspace.operating){overscroll-behavior-y:none}
 #workspace.operating{display:grid;grid-template-columns:minmax(0,1.26fr) minmax(350px,1fr);align-items:start;gap:28px}
 #transport{margin-top:0}
 #stage{position:sticky;top:12px;max-height:calc(100vh - 24px);overflow:auto;scrollbar-width:thin;scrollbar-color:var(--line) var(--field)}
 #workspace:not(.operating) #current{font-size:clamp(32px,4vw,58px)}
}
@media(max-width:375px){#seek{grid-template-columns:1fr 1fr}#seek label{grid-column:1/-1}button{padding-inline:7px}#grid{grid-template-columns:1fr 1fr}}
@media(forced-colors:active){button{border-color:ButtonText}.live,.selected{outline:2px solid Highlight}}
</style></head>
<body>
<header><h1><svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="22" height="22" aria-hidden="true"><path fill-rule="evenodd" fill="#FAF9F2" transform="translate(0 0)" d="M4 13 H22 C43 13 51 24 56 34 L39 51 C21 48 10 36 4 13 Z"/><path fill-rule="evenodd" fill="#FAF9F2" transform="translate(0 0)" d="M7 89 L65 31 Q77 19 88 31 L98 41 C88 40 81 43 75 53 L66 69 C58 83 48 89 30 89 Z"/></svg>PaxCue Remote</h1><div class="bar"><span id="badge">Disconnected</span><button id="disconnect" hidden>Disconnect</button></div></header>
<section id="connection" aria-label="Connect">
 <label>Remote mode<select id="mode"><option value="control">Operator or stage monitor</option><option value="picture">Audience picture monitor</option></select></label>
 <label><span id="tokenLabel">Operator or monitor token</span><input id="key" type="password" autocomplete="off" autocorrect="off" autocapitalize="none" spellcheck="false" aria-describedby="warning status"></label>
 <p id="warning">Paste a session token to connect. Only an operator token can control the service. Use a trusted private network.</p>
 <p id="status" role="status"></p>
</section>
<img id="picture" alt="Audience picture preview" hidden>
<p id="pictureNote" hidden>Silent preview at reduced frame rate</p>
<main id="workspace" hidden>
 <section id="stage" aria-label="Stage monitor">
  <div class="current"><span class="meta" id="program">Current</span><span id="nowName"></span></div>
  <div id="current"></div>
  <div id="upcoming"><div class="upcoming"><span class="meta">Next</span><span id="nextName"></span></div><div id="next"></div></div>
  <p id="stageMessage" role="status"></p>
  <p id="timers"></p>
 </section>
 <section id="controls" aria-label="Operator controls" hidden>
  <div id="transport">
   <button data-cmd="previous">Previous</button><button data-cmd="next" class="primary">Next</button>
   <button data-cmd="blackout" id="blackout" class="caution">Blackout</button><button data-cmd="clear-slide">Clear slide</button>
  </div>
  <p id="feedback" role="status"></p>
  <div id="seek">
   <label>Cue number<input id="cue" type="number" min="1" step="1" inputmode="numeric" required></label>
   <button data-cmd="take" id="take" disabled>Take cue</button><button data-cmd="status">Refresh</button>
  </div>
  <div class="bar" id="timerTools" hidden><h2>Service countdown</h2><div class="actionPair"><button id="tminus" aria-label="Subtract one minute">−1 min</button><button id="tplus" aria-label="Add one minute">+1 min</button></div></div>
  <div id="extras"></div>
  <div id="cueList" hidden><h2 tabindex="-1">Cues</h2><div id="grid"></div><button id="more" hidden>Show more cues</button></div>
 </section>
</main>
<script nonce="__NONCE__">
const $=id=>document.getElementById(id);
function text(e,value){value=value||'';if(e.textContent!==value)e.textContent=value;}
function element(tag,label,kind){
 const e=document.createElement(tag);if(label)text(e,label);if(kind)e.className=kind;return e;
}
let pictureUrl=null,operator=false,reading=false,writing=false,rejected=false,version=0;
let cues=[],shown=24,groupsKey='',options=[],tiles=[];
function clearPicture(){
 if(pictureUrl)URL.revokeObjectURL(pictureUrl);
 pictureUrl=null;$('picture').removeAttribute('src');$('picture').hidden=$('pictureNote').hidden=true;
}
function mark(node,color){
 if(typeof color==='string'&&/^#[0-9a-f]{6}$/i.test(color)){
  if(node.dataset.mark!==color){node.dataset.mark=color;node.style.setProperty('--group',color);}
 }else if(node.hasAttribute('data-mark')){node.removeAttribute('data-mark');node.style.removeProperty('--group');}
}
function connection(label,connected){
 $('badge').dataset.connected=String(connected);
 text($('badge'),label);$('disconnect').hidden=!connected;$('connection').hidden=connected;
}
function clearControls(){
 $('grid').replaceChildren();$('extras').replaceChildren();
 $('cue').value='';$('take').disabled=true;$('cueList').hidden=true;
 text($('feedback'),'');tiles=[];cues=[];shown=24;groupsKey='';options=[];
}
function buildOptions(d){
 const key=JSON.stringify([d.Macros,d.Looks,d.Props]);
 if(groupsKey!==key){
  groupsKey=key;options=[];$('extras').replaceChildren();
  for(const [cmd,title,list] of [['macro','Macros',d.Macros],['look','Looks',d.Looks],['prop','Props',d.Props]]){
   if(!list?.length)continue;
   const section=element('details'),row=element('div',null,'extrasGroup');
   section.append(element('summary',title));section.append(row);$('extras').append(section);
   for(const name of list){
    const b=element('button',name);b.onclick=()=>command(cmd,null,name);
    row.append(b);if(cmd!=='macro')options.push({cmd,name,b});
   }
  }
 }
 for(const {cmd,name,b} of options){
  const on=cmd==='look'?name===d.Look:(d.PropsUp||[]).includes(name);
  if(b.ariaPressed!==String(on)){b.ariaPressed=String(on);b.className=on?'live':'';}
 }
}
function syncNumberedTake(){
 const field=$('cue'),number=Number(field.value),known=cues.find(c=>c.Index===number);
 const off=!!known?.Disabled;
 $('take').disabled=!number||!field.validity.valid||!Number.isSafeInteger(number)||off;
 $('take').title=off?'This cue is disabled.':'';
 field.ariaInvalid=String(off);
}
function showCues(){
 syncNumberedTake();
 const count=Math.min(cues.length,shown);
 $('cueList').hidden=!count;$('more').hidden=count===cues.length;
 while(tiles.length>count)tiles.pop().b.remove();
 for(let n=0;n<count;n++){
  const c=cues[n],previous=tiles[n],index=c.Index,disabled=!!c.Disabled,key=c.OccurrenceKey;
  // Legacy replies have no stable key. Keep their numeric take, but never reuse
  // a pressed tile for a new label. New replies also guard the server-side race.
  const target=key??JSON.stringify([c.Title,c.Section,c.Label]);
  if(!previous||previous.index!==index||previous.target!==target||previous.b.disabled!==disabled){
   const b=element('button'),meta=element('span',null,'meta'),num=element('span'),badge=element('span');
   const title=element('strong'),part=element('span',null,'part');
   meta.append(num);meta.append(badge);b.append(meta);b.append(title);b.append(part);
   b.disabled=disabled;
   b.onclick=()=>{
    if(b.disabled||tiles[n]?.b!==b)return;
    return command('take',index,null,0,key);
   };
   tiles[n]={b,num,badge,title,part,index,target};
   if(previous){
    if(document.activeElement===previous.b||previous.b.matches?.(':active'))
     text($('feedback'),disabled?'This cue is disabled.':'The service order changed. Choose the cue again.');
    previous.b.replaceWith(b);
   }else $('grid').append(b);
  }
  const {b,num,badge,title,part}=tiles[n];
  const name=c.Label||c.Section||'';
  const subtitle=c.Section&&name!==c.Section&&!name.startsWith(c.Section+' ')?c.Section+'  '+name:name;
  const state=disabled?'Disabled':c.Live?'Live':c.Selected?'Selected':'';
  mark(num,c.SectionColor);
  text(num,String(c.Index));text(title,c.Title||name);text(part,c.Title&&subtitle!==c.Title?subtitle:'');text(badge,state);
  const kind='cue'+(c.Live?' live':c.Selected?' selected':'');
  const label=[(disabled?'Cue ':'Take cue ')+c.Index,c.Title,part.textContent,state].filter(Boolean).join(', ');
  if(b.className!==kind)b.className=kind;
  if(b.ariaLabel!==label)b.ariaLabel=label;
 }
}
function render(d,reveal=false){
 operator=d.Ok===true&&d.CanControl===true;
 $('workspace').hidden=!d.Ok;$('workspace').classList.toggle('operating',operator);$('controls').hidden=!operator;
 if(!operator)clearControls();
 if(!d.Ok){
  connection('Disconnected',false);clearPicture();
  for(const id of ['current','next','nowName','nextName','timers','stageMessage'])text($(id),'');
  text($('status'),d.Message||'');return;
 }
 connection(operator?'Operator':'Monitor',true);text($('status'),'');
 text($('program'),d.Black?'Blackout':d.Current||d.CurrentText?'Current':'Standby');
 $('program').className=d.Black?'meta black':'meta';
 $('program').dataset.idle=String(!d.Black&&!d.Current&&!d.CurrentText);
 mark($('nowName'),d.CurrentSectionColor);
 mark($('nextName'),d.NextSectionColor);
 text($('nowName'),d.Current!==d.CurrentText?d.Current:'');
 text($('current'),d.CurrentText);
 $('upcoming').hidden=!d.Next&&!d.NextText;
 text($('nextName'),d.Next!==d.NextText?d.Next:'');text($('next'),d.NextText);
 text($('timers'),d.Timers);$('timers').hidden=!d.Timers;text($('stageMessage'),d.StageMessage);
 if(!operator)return;
 text($('blackout'),d.Black?'End blackout':'Blackout');$('blackout').ariaPressed=String(!!d.Black);
 $('timerTools').hidden=!d.Timers;
 buildOptions(d);cues=Array.isArray(d.Cues)?d.Cues:[];
 // Keep the active cue reachable without replacing the button under a finger or keyboard focus.
 const live=cues.findIndex(c=>c.Live),active=live>=0?live:cues.findIndex(c=>c.Selected);
 if(active>=shown)shown=Math.ceil((active+1)/24)*24;
 showCues();
 // Only an explicit navigation command moves the independently scrolling
 // desktop list. Never pull focus, follow polls, or shift the mobile page.
 if(reveal&&active>=0){
  const list=$('cueList'),target=tiles[active]?.b;
  if(target&&list.scrollHeight>list.clientHeight&&getComputedStyle(list).overflowY==='auto'){
   const visible=list.getBoundingClientRect(),row=target.getBoundingClientRect();
   const top=visible.top+list.querySelector('h2').offsetHeight+4,bottom=visible.bottom-4;
   if(row.top<top)list.scrollTop+=row.top-top;
   else if(row.bottom>bottom)list.scrollTop+=row.bottom-bottom;
  }
 }
}

function token(){return $('key').value.trim();}
function inPicture(){return $('mode').value==='picture';}
function activeCheck(key,picture,serial){return serial===version&&key===token()&&picture===inPicture();}
function timeout(ms){
 if(typeof AbortSignal.timeout==='function')return AbortSignal.timeout(ms);
 const controller=new AbortController();setTimeout(()=>controller.abort(),ms);return controller.signal;
}
async function picture(){
 const key=token();if(key.length!==48||!inPicture()||reading||rejected||document.hidden)return;
 reading=true;const serial=version;
 try{
  const response=await fetch('/screen',{headers:{'X-Presenter-Token':key},cache:'no-store',signal:timeout(2500)});
  if(!activeCheck(key,true,serial))return;
  if(!response.ok){rejected=response.status===403;throw Error();}
  const blob=await response.blob();if(!activeCheck(key,true,serial))return;
  const url=URL.createObjectURL(blob);if(pictureUrl)URL.revokeObjectURL(pictureUrl);pictureUrl=url;
  $('picture').src=url;$('picture').hidden=$('pictureNote').hidden=false;
  connection('Picture monitor',true);text($('status'),'');
 }catch{
  if(activeCheck(key,true,serial))render({Ok:false,Message:'Picture unavailable. Check the picture token and the network.'});
 }finally{if(serial===version)reading=false;}
}
async function command(name,index,textValue,seconds,occurrenceKey){
 const key=token(),read=name==='status';
 if(key.length!==48||inPicture()||rejected||(!read&&!operator))return;
 if(writing){if(!read)text($('feedback'),'Wait for the previous action to finish.');return;}
 if(read&&reading)return;
 // A pending status poll must never consume an operator action. Ignore its late response.
 if(read)reading=true;
 else{version++;reading=false;writing=true;text($('feedback'),'');$('controls').ariaBusy='true';}
 const serial=version;
 try{
  const response=await fetch('/command',{
   method:'POST',headers:{'Content-Type':'application/json','X-Presenter-Token':key},
   body:JSON.stringify({command:name,index:index||null,name:textValue||null,seconds:seconds||0,occurrenceKey}),
   cache:'no-store',signal:timeout(4500)
  });
  const reply=await response.json();
  if(!activeCheck(key,false,serial))return;
  if(!response.ok){
   rejected=response.status===403;
   render({Ok:false,Message:rejected?'Token rejected. Check the token and remote mode.':'Unable to connect to PaxCue.'});
  }else if(!reply.Ok&&!read&&operator&&reply.CanControl){
   if(name==='take'&&Array.isArray(reply.Cues)){cues=reply.Cues;showCues();}
   text($('feedback'),name==='timer-add'?'No active service countdown.':reply.Message||'Action unavailable.');
  }else render(reply,name==='previous'||name==='next'||name==='take');
 }catch{
  if(activeCheck(key,false,serial))render({Ok:false,Message:read?'Connection lost. Check the network.':'Connection lost. Check the live output before trying again.'});
 }finally{
  if(serial===version){reading=writing=false;$('controls').ariaBusy='false';}
 }
}
function resetRemote(){
 version++;rejected=reading=writing=false;render({Ok:false});
 text($('tokenLabel'),inPicture()?'Picture token':'Operator or monitor token');
 text($('warning'),inPicture()?'Use the separate picture token for silent audience previews on a trusted private network.':'Paste a session token to connect. Only an operator token can control the service. Use a trusted private network.');
}
function connect(){
 resetRemote();const length=token().length;
 if(length!==48){if(length)text($('status'),'A session token has 48 characters.');return;}
 text($('status'),'Connecting…');if(inPicture())picture();else command('status');
}
$('tminus').onclick=()=>command('timer-add',null,null,-60);
$('tplus').onclick=()=>command('timer-add',null,null,60);
$('disconnect').onclick=()=>{$('key').value='';resetRemote();$('key').focus();};
$('key').addEventListener('input',connect);
$('mode').addEventListener('change',connect);
$('picture').addEventListener('error',()=>{if(pictureUrl)render({Ok:false,Message:'Unable to show the audience picture.'});});
$('cue').addEventListener('input',()=>{
 syncNumberedTake();
 text($('feedback'),$('take').title);
});
// A native button clicks on every repeated Enter keydown. A fast response
// can complete while the same operator press is still held.
$('controls').addEventListener('keydown',e=>{
 if(e.key==='Enter'&&e.repeat)e.preventDefault();
},true);
$('cue').addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.repeat&&!$('take').disabled){e.preventDefault();$('take').click();}});
$('more').onclick=()=>{
 const first=tiles.length;
 shown+=24;showCues();
 // Only an explicit expansion may reveal a new button. Focusing it using
 // browser defaults can race an unfinished wheel scroll and clip the outline.
 const target=tiles.slice(first).find(tile=>!tile.b.disabled)?.b??
  ($('more').hidden?$('cueList').querySelector('h2'):$('more'));
 target.focus({preventScroll:true});
 target.scrollIntoView({behavior:'instant',block:'nearest',inline:'nearest'});
};
document.querySelectorAll('button[data-cmd]').forEach(b=>b.onclick=()=>command(b.dataset.cmd,b.dataset.cmd==='take'?Number($('cue').value):null));
document.addEventListener?.('visibilitychange',()=>{
 if(inPicture()){
  if(document.hidden){version++;reading=false;clearPicture();}
  else picture();
 }
});
setInterval(()=>{if(inPicture())picture();},400);
setInterval(()=>{if(!inPicture())command('status');},1000);
</script></body></html>
""";
 async Task Serve(TcpClient client){
  try{
   using var deadline=CancellationTokenSource.CreateLinkedTokenSource(stopToken);deadline.CancelAfter(TimeSpan.FromSeconds(4));var token=deadline.Token;using var stream=client.GetStream();
   var header=new List<byte>();var one=new byte[1];int tail=0;
   while(header.Count<8192){if(await stream.ReadAsync(one,token)==0)return;byte b=one[0];header.Add(b);tail=unchecked((tail<<8)|b);if(tail==0x0d0a0d0a)break;}
   if(tail!=0x0d0a0d0a)return;
   var lines=Encoding.ASCII.GetString(header.ToArray()).Split("\r\n",StringSplitOptions.RemoveEmptyEntries);
   if(lines.Length==0)return;var req=lines[0].Split(' ');if(req.Length!=3)return;
   var h=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(var line in lines.Skip(1)){int i=line.IndexOf(':');if(i<=0||!h.TryAdd(line[..i],line[(i+1)..].Trim()))return;}
   if(h.GetValueOrDefault("Host")!=bind+":"+Port)return;
   if(h.ContainsKey("Transfer-Encoding"))return;
   string response="",contentType,code,csp;byte[]? binary=null;
   var nonce=Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
   csp="default-src 'none'; script-src 'nonce-"+nonce+"'; style-src 'unsafe-inline'; connect-src 'self'; img-src blob:; frame-ancestors 'none'; base-uri 'none'";
   if(req[0]=="GET"&&req[1]=="/"){response=OperatorWeb.Remote(Page).Replace("__NONCE__",nonce);contentType="text/html; charset=utf-8";code="200 OK";}
   else if(req[0]=="GET"&&req[1]=="/screen"){
    contentType="text/plain";var supplied=h.GetValueOrDefault("X-Presenter-Token")??"";var origin=h.GetValueOrDefault("Origin");
    bool same=origin==null||origin==Url.TrimEnd('/');bool permitted=ScreenToken!=null&&supplied.Length==ScreenToken.Length&&CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied),Encoding.UTF8.GetBytes(ScreenToken));
    if(!same||!permitted){code="403 Forbidden";response="Unauthorized";}
    else if(picture==null){code="404 Not Found";response="Picture monitoring disabled";}
    else{try{binary=await picture(token);token.ThrowIfCancellationRequested();if(binary.Length is <10 or >1_000_000)throw new IOException("Invalid preview length");contentType="image/jpeg";code="200 OK";}catch{binary=null;code="503 Service Unavailable";response="Picture unavailable";}}
   }
   else if(req[0]=="POST"&&req[1]=="/command"){
    contentType="application/json";
    var supplied=h.GetValueOrDefault("X-Presenter-Token")??"";var origin=h.GetValueOrDefault("Origin");
    bool sameOrigin=origin==null||origin==Url.TrimEnd('/');bool operatorToken=supplied.Length==Token.Length&&CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied),Encoding.UTF8.GetBytes(Token));bool monitorToken=supplied.Length==MonitorToken.Length&&CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied),Encoding.UTF8.GetBytes(MonitorToken));bool valid=sameOrigin&&(operatorToken||monitorToken);
    if(!int.TryParse(h.GetValueOrDefault("Content-Length"),out int len)||len<1||len>8192){code="400 Bad Request";response=JsonSerializer.Serialize(new ControlReply(false,"Bad body length"));}
    else{
     byte[] body=new byte[len];await stream.ReadExactlyAsync(body,token);
     if(!valid){code="403 Forbidden";response=JsonSerializer.Serialize(new ControlReply(false,"Unauthorized"));}
     else{ControlReply reply;try{var cmd=JsonSerializer.Deserialize<ControlCommand>(body,new JsonSerializerOptions{PropertyNameCaseInsensitive=true});if(monitorToken&&cmd?.Command!="status")reply=new(false,"Monitor token cannot control output");else{reply=ControlCommands.Known(cmd?.Command)?await handle(cmd! with{Token=null},token):new(false,"Unknown command");if(monitorToken)reply=reply with{CanControl=false,Cues=null,Macros=null,Looks=null,Props=null,PropsUp=null,CurrentSectionColor=null,NextSectionColor=null};}}catch{reply=new(false,"Invalid request");}
     code="200 OK";response=JsonSerializer.Serialize(reply);}
    }
   }else{code="404 Not Found";contentType="text/plain";response="Not found";}
   byte[] payload=binary??Encoding.UTF8.GetBytes(response);
   byte[] prefix=Encoding.ASCII.GetBytes("HTTP/1.1 "+code+"\r\nContent-Type: "+contentType+"\r\nContent-Length: "+payload.Length+"\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: "+csp+"\r\n\r\n");
   await stream.WriteAsync(prefix,token);await stream.WriteAsync(payload,token);
  }catch(IOException){}catch(OperationCanceledException){}catch(SocketException){}
 }
 public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;stop.Cancel();listener.Stop();stop.Dispose();}
}
