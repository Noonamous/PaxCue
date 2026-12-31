// Run only from Browser.ps1. Browser traffic is limited to the two loopback fixture
// servers. The test does not load styles, replace HTML, change the DOM or use a user profile.
import { spawn } from 'node:child_process';
import { measureLayout } from './BrowserLayout.mjs';
import { checkOutline } from './FocusCheck.mjs';
import { evaluateRefresh, isStatusRead } from './RefreshCheck.mjs';
import { mkdirSync, readFileSync, writeFileSync, appendFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { join } from 'node:path';
import { setTimeout as pause } from 'node:timers/promises';

const cfg = JSON.parse(readFileSync(0, 'utf8'));
const [executable, disposable, refreshMode='normal', activation='pointer'] = process.argv.slice(2);
if(!['pointer','enter','space'].includes(activation))throw Error('Unknown expansion input');
if(!['normal','settled'].includes(refreshMode))throw Error('Unknown refresh mode');
const settled=refreshMode==='settled';
let awaitStatus=false, heldStatus;
const urls = [cfg.remote, cfg.team];
if(!urls.every(url => /^http:\/\/127\.0\.0\.1:\d+\/$/.test(url))) throw Error('Only local fixture ports are allowed.');
const local = new Set(urls.map(url => new URL(url).origin));
const profile = join(disposable, 'private-profile');
mkdirSync(profile);
const reject = createServer(socket => socket.destroy());
await new Promise(resolve => reject.listen(0, '127.0.0.1', resolve));
const browser = spawn(executable, [
    '--headless=new','--lang=en-US','--incognito','--no-first-run','--no-default-browser-check','--no-startup-window',
    '--remote-debugging-pipe','--user-data-dir='+profile,'--disable-background-networking',
    '--disable-client-side-phishing-detection','--disable-component-update','--disable-sync',
    '--disable-default-apps','--disable-extensions','--disable-domain-reliability','--disable-breakpad',
    '--disable-crash-reporter','--disable-quic','--disable-gpu','--mute-audio',
    '--disable-features=MediaRouter,OptimizationHints,Translate,AutofillServerCommunication',
    '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1',
    '--proxy-server=http://127.0.0.1:'+reject.address().port,'--proxy-bypass-list=127.0.0.1'
], { windowsHide:true, stdio:['ignore','ignore','pipe','pipe','pipe'] });
const send = browser.stdio[3], receive = browser.stdio[4], requests = new Map();
const done = new Promise(resolve => browser.once('exit', resolve));
const redact = text => String(text).replace(/[0-9a-f]{32,48}/ig,'[redacted]');
let sequence=0, session, buffer='', failure, blocked=0, total=0, failures=0;
browser.stderr.resume();
browser.on('error', error => {failure='Could not start the private browser. '+error.code;});
send.on('error', () => {failure='Browser input pipe closed.';});
receive.on('error', () => {failure='Browser output pipe closed.';});
function request(method, params={}, top=false) {
    return new Promise((resolve,reject) => {
        if(failure)return reject(Error(failure));
        const id=++sequence;
        const timer=setTimeout(()=>{requests.delete(id);reject(Error('Timeout during '+method));},12000);
        requests.set(id,{resolve,reject,timer,method});
        send.write(JSON.stringify({id,method,params,sessionId:top?undefined:session})+'\0');
    });
}
receive.setEncoding('utf8');
receive.on('data',data=>{
    buffer+=data;
    for(let end;(end=buffer.indexOf('\0'))>=0;){
        const msg=JSON.parse(buffer.slice(0,end));
        buffer=buffer.slice(end+1);
        if(msg.id){
            const job=requests.get(msg.id);
            if(!job)continue;
            clearTimeout(job.timer);requests.delete(msg.id);
            if(msg.error)job.reject(Error(job.method+' '+redact(msg.error.message)));
            else job.resolve(msg.result);
        }else if(msg.method==='Fetch.requestPaused' && msg.sessionId===session){
            const {requestId,request:resource}=msg.params;
            const allowed=local.has(new URL(resource.url).origin);
            if(!allowed)blocked++;
            // Diagnostics may delay exactly one local status read. Never pause
            // a take, timer, team action or any request outside the allowlist.
            if(allowed&&awaitStatus&&isStatusRead(cfg.remote,resource)){
                awaitStatus=false;
                heldStatus=requestId;
                continue;
            }
            const go=allowed?request('Fetch.continueRequest',{requestId}):
                request('Fetch.failRequest',{requestId,errorReason:'BlockedByClient'});
            go.catch(()=>{failure='Could not complete a local request.';});
        }else if(msg.method==='Runtime.exceptionThrown')failure='JavaScript exception in the shipped page.';
    }
});
function check(condition,label){
    if(!condition)throw Error(label);
    console.log('PASS  '+label);
}
async function read(fn,...args){
    const expression='('+fn.toString()+')('+args.map(v=>JSON.stringify(v)).join(',')+')';
    const reply=await request('Runtime.evaluate',{expression,returnByValue:true});
    if(reply.exceptionDetails)throw Error('Could not read the rendered control.');
    return reply.result.value;
}
async function until(fn,label,...args){
    for(let attempt=0;attempt<65;attempt++){
        if(await read(fn,...args))return;
        await pause(100);
    }
    throw Error('Timed out waiting for '+label);
}
async function resize(width,height){
    await request('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:width<900});
    await pause(130);
}
async function navigate(url,selector){
    await request('Page.navigate',{url});
    await until((query,address)=>location.origin===address&&document.readyState==='complete'&&
        !!document.querySelector(query),'the shipped page',selector,new URL(url).origin);
}
// Reach links and offscreen buttons with ordinary pointer-wheel input. Never set
// scrollTop, scrollIntoView, focus or geometry for the active cue assertions.
async function wheel(x,y,deltaY){
    await request('Input.dispatchMouseEvent',{type:'mouseWheel',x,y,deltaX:0,deltaY});
    await pause(180);
}
async function click(query){
    for(let pass=0;pass<5;pass++){
        const point=await read(q=>{
            const e=document.querySelector(q);
            if(!e||e.disabled||!e.getClientRects().length)return;
            const r=e.getBoundingClientRect(),x=r.left+r.width/2,y=r.top+r.height/2;
            if(e.contains(document.elementFromPoint(x,y)))return {x,y};
            for(let p=e.parentElement;p&&p!==document.body;p=p.parentElement){
                if(p.scrollHeight<=p.clientHeight||!['auto','scroll'].includes(getComputedStyle(p).overflowY))continue;
                const area=p.getBoundingClientRect();
                const center=(Math.max(0,area.top)+Math.min(innerHeight,area.bottom))/2;
                return {x:area.left+area.width/2,y:center,delta:y-center};
            }
            return {x:4,y:20,delta:y-innerHeight/2};
        },query);
        if(!point)throw Error('Control not available '+query);
        if(point.delta!==undefined){await wheel(point.x,point.y,point.delta);continue;}
        for(const type of ['mousePressed','mouseReleased'])await request('Input.dispatchMouseEvent',{type,...point,button:'left',clickCount:1});
        return;
    }
    throw Error('Could not reach control with pointer input '+query);
}
async function key(key,windowsVirtualKeyCode,modifiers=0){
    for(const type of ['keyDown','keyUp'])await request('Input.dispatchKeyEvent',{type,key,code:key,windowsVirtualKeyCode,modifiers});
}
async function expandByKeyboard(){
    const route=[];
    for(let n=0;n<72;n++){
        const entry=await read(()=>{
            const e=document.activeElement;
            return {more:e===document.querySelector('#more'),
                cue:Array.prototype.indexOf.call(document.querySelector('#grid').children,e)};
        });
        route.push(entry);
        if(entry.more)break;
        await key('Tab',9);
    }
    writeFileSync('tab-path.json',JSON.stringify(route,null,2)+'\n');
    if(!route.at(-1)?.more)throw Error('Tab did not reach Show more cues');
    // Native activation needs the character as well as the key code over CDP.
    const space=activation==='space',code=space?'Space':'Enter',vk=space?32:13,text=space?' ':'\r';
    const button={key:space?' ':'Enter',code,windowsVirtualKeyCode:vk,nativeVirtualKeyCode:vk};
    await request('Input.dispatchKeyEvent',{type:'keyDown',...button,text,unmodifiedText:text});
    await request('Input.dispatchKeyEvent',{type:'keyUp',...button});
}
async function contrastView(name){
    await request('Emulation.setEmulatedMedia',{features:[
        {name:'forced-colors',value:'active'},{name:'prefers-reduced-motion',value:'reduce'}
    ]});
    check(await read(()=>matchMedia('(forced-colors: active)').matches&&matchMedia('(prefers-reduced-motion: reduce)').matches&&
        [...document.querySelectorAll('button')].every(b=>getComputedStyle(b).transitionDuration==='0s')),
        name+' recognizes high contrast and removes button transitions');
    await shot(name);
    await request('Emulation.setEmulatedMedia',{features:[]});
    await pause(200);
}
async function typeToken(secret){
    await click('#key');
    await request('Input.insertText',{text:secret});
}
async function top(){
    const y=await read(()=>scrollY);
    if(y>0)await wheel(4,20,-y-10);
}
async function dateInput(id,mmddyyyy){
    await read(id=>document.getElementById(id).focus(),id);
    // The browser's native date editor handles keyboard input, including validation.
    for(const digit of mmddyyyy){
        for(const type of ['keyDown','keyUp'])await request('Input.dispatchKeyEvent',{type,
            key:digit,code:'Digit'+digit,text:type==='keyDown'?digit:'',windowsVirtualKeyCode:digit.charCodeAt(0)});
    }
    const expected=mmddyyyy.slice(4)+'-'+mmddyyyy.slice(0,2)+'-'+mmddyyyy.slice(2,4);
    const actual=await read(id=>document.getElementById(id).value,id);
    if(actual!==expected)throw Error('Date input '+id+' expected '+expected+', rendered '+actual);
}
async function reveal(selector){
    const delta=await read(q=>document.querySelector(q).getBoundingClientRect().top,selector);
    if(Math.abs(delta)>1)await wheel(4,20,delta);
}
async function cueState(){
    return read(()=>{
        const list=document.querySelector('#cueList'),tile=document.querySelector('#grid .live');
        const scroller=list.getBoundingClientRect(),heading=list.querySelector('h2').getBoundingClientRect();
        const row=tile?.getBoundingClientRect();
        const lower=Math.min(innerHeight,scroller.bottom),upper=Math.max(0,heading.bottom,scroller.top);
        const focused=document.activeElement,grid=document.querySelector('#grid');
        const focusIndex=Array.prototype.indexOf.call(grid.children,focused);
        const box=focusIndex<0?null:focused.getBoundingClientRect();
        const state={page:scrollY,scroll:list.scrollTop,active:focused.dataset.cmd||focused.id,
            cue:Number(tile?.querySelector('.meta span')?.textContent),
            ms:performance.now(),polls:performance.getEntriesByType('resource').filter(e=>e.name.endsWith('/command')).length,
            count:grid.children.length,focusIndex,focusTop:box?.top,focusBottom:box?.bottom,
            focusVisible:!!box&&box.top>=upper-1&&box.bottom<=lower+1,
            visible:!!row&&row.top>=upper-1&&row.bottom<=lower+1,
            top:row?.top,bottom:row?.bottom,upper,lower};
        if(box){
            const style=getComputedStyle(focused);
            const clips=['auto','scroll','hidden','clip'].includes(getComputedStyle(list).overflowY);
            const left=scroller.left+list.clientLeft,top=scroller.top+list.clientTop;
            state.ring={
                left:Math.max(0,clips?left:0),
                right:Math.min(document.documentElement.clientWidth,clips?Math.min(scroller.right,left+list.clientWidth):innerWidth),
                top:Math.max(0,heading.bottom,clips?top:0),
                bottom:Math.min(innerHeight,clips?Math.min(scroller.bottom,top+list.clientHeight):innerHeight),
                box:{left:box.left,right:box.right,top:box.top,bottom:box.bottom},
                width:parseFloat(style.outlineWidth),offset:parseFloat(style.outlineOffset),
                painted:focused.matches(':focus-visible')&&!['none','hidden'].includes(style.outlineStyle)&&
                    !['transparent','rgba(0, 0, 0, 0)'].includes(style.outlineColor)
            };
        }
        return state;
    });
}
async function observePaint(){
    // Read after a rendering frame. No focus, scroll, styles or DOM are changed.
    const result=await request('Runtime.evaluate',{
        expression:'new Promise(resolve=>requestAnimationFrame(()=>resolve(true)))',
        returnByValue:true,awaitPromise:true
    });
    if(result.exceptionDetails||!result.result.value)throw Error('Could not observe the local page frame');
    return cueState();
}
async function holdStatusRead(){
    awaitStatus=true;
    for(let i=0;i<100&&!heldStatus;i++)await pause(25);
    if(!heldStatus)throw Error('Could not isolate the next local status read');
}
async function resumeStatusRead(){
    const requestId=heldStatus;
    heldStatus=undefined;
    if(requestId)await request('Fetch.continueRequest',{requestId});
}
async function navigation(label,index,before,focus,desktop=true){
    await until(n=>Number(document.querySelector('#grid .live .meta span')?.textContent)===n,'cue '+index,index);
    const after=await cueState();
    const reposition=desktop&&cfg.pax;
    const ok=after.active===focus&&Math.abs(after.page-before.page)<2&&(!reposition||after.visible);
    const info=[label,index,focus,after.active,before.page,after.page,before.scroll,after.scroll,after.upper,after.lower,
        after.top,after.bottom,reposition,ok?'PASS':'FAIL'];
    appendFileSync('browser-navigation.tsv',info.join('\t')+'\n');
    check(ok,label+' kept focus and page position'+(reposition?' with the full active tile visible':''));
}
async function numbered(index,desktop=true){
    await click('#cue');
    for(let n=0;n<3;n++)await key('ArrowRight',39);
    for(let n=0;n<3;n++)await key('Backspace',8);
    await request('Input.insertText',{text:String(index)});
    const before=await cueState();
    await key('Enter',13);
    await navigation((desktop?'Numbered desktop':'Numbered phone')+' take '+index,index,before,'cue',desktop);
}
async function shot(name){
    await pause(160);
    const {viewport,width,height,extent,controls,clipped,unnamed,small,contrast,review}=await read(measureLayout);
    const low=contrast.filter(row=>row.at(-1)!=='PASS');
    for(const row of new Set(contrast.map(item=>item.join('\t'))))appendFileSync('browser-contrast.tsv',name+'\t'+row+'\n');
    const ok=extent<=width+1&&!clipped.length&&!unnamed.length&&!small.length&&!low.length&&contrast.length>0;
    appendFileSync('browser-layout.tsv',[name,viewport,height,width,extent,controls,clipped.join(','),unnamed.join(','),
        small.join(','),contrast.length,low.length,review.join(','),ok?'PASS':'FAIL'].join('\t')+'\n');
    const png=await request('Page.captureScreenshot',{format:'png',fromSurface:true,captureBeyondViewport:false});
    writeFileSync(name+'.png',Buffer.from(png.data,'base64'));
    if(!ok){failures++; console.log('FAIL  Layout, contrast or accessible names in '+name);}
    if(review.length)console.log('REVIEW  Non-solid backgrounds in '+name+': '+review.join(', '));
    total++;
}

try {
    const version=await request('Browser.getVersion',{},true);
    console.log('Engine '+version.product+'. Private profile and local control pipe.');
    const target=await request('Target.createTarget',{url:'about:blank'},true);
    session=(await request('Target.attachToTarget',{targetId:target.targetId,flatten:true},true)).sessionId;
    await request('Page.enable');await request('Runtime.enable');await request('Fetch.enable',{patterns:[{urlPattern:'*'}]});
    await request('Page.bringToFront');
    writeFileSync('browser-layout.tsv','View\tViewport\tHeight\tClient width\tDocument width\tControls\tClipped\tUnnamed\tSmall targets\tText samples\tLow contrast\tManual review\tOutcome\n');
    writeFileSync('browser-contrast.tsv','View\tControl\tText\tBackground\tSize\tWeight\tContrast\tRequired\tOutcome\n');
    writeFileSync('browser-navigation.tsv','Action\tCue\tExpected focus\tFocus\tPage before\tPage after\tGrid before\tGrid after\tTop limit\tBottom limit\tCue top\tCue bottom\tRequire visible\tOutcome\n');
    await resize(390,844);
    await navigate(cfg.remote,'#key');
    const accessibility=await request('Accessibility.getFullAXTree');
    const heading=accessibility.nodes.some(n=>!n.ignored&&n.role?.value==='heading'&&n.name?.value==='Connect to PaxCue');
    check(heading===cfg.pax,cfg.pax?'Connect to PaxCue is a heading in the accessibility tree':'Original Classic connect page retained');
    await shot('connect-phone');
    await typeToken('sample');
    await until(()=>!!document.querySelector('#status').textContent,'short token help');
    await shot('connect-help-phone');
    for(let i=0;i<6;i++)await key('Backspace',8);
    await until(()=>!document.querySelector('#key').value,'empty local token');
    await typeToken(cfg.control);
    await until(()=>!document.querySelector('#controls').hidden&&!!document.querySelector('#grid .live'),'operator cues');
    await top();await shot('operator-phone');
    await reveal('#cueList');await shot('cues-phone');await top();
    await resize(320,640);await shot('operator-small');
    await resize(768,1024);await shot('operator-tablet');
    await resize(840,680);await top();await shot('operator-breakpoint');
    await resize(1920,1080);await top();await shot('operator-wide');
    await resize(1366,768);await top();await shot('operator');
    check(await read(()=>document.querySelector('#current').textContent.includes('Before the bells')&&
        !document.querySelector('#current').textContent.includes('[')),'Operator receives the fixture words without embedded chord notation');
    await click('button[data-cmd="next"]');
    await until(()=>document.querySelector('#current').textContent.includes('The hill'),'the next slide');
    await top();await shot('next');
    if(settled)await holdStatusRead();
    if(activation==='pointer')await click('#more');
    else await expandByKeyboard();
    await until(count=>document.querySelectorAll('#grid .cue').length===count,'all group visits',cfg.colors.length);
    const markers=await read(()=>{
        const list=[document.querySelector('#nowName'),document.querySelector('#nextName'),...document.querySelectorAll('#grid .cue .meta > span:first-child')];
        return list.map(e=>{
            const paint=getComputedStyle(e,'::before');
            const components=paint.backgroundColor.match(/\d+/g);
            const actual=components?.length===3?'#'+components.map(n=>Number(n).toString(16).padStart(2,'0')).join('').toUpperCase():'';
            return {source:e.dataset.mark||'',actual,shown:paint.content!=='none'&&parseFloat(paint.width)>=8&&parseFloat(paint.height)>=8};
        });
    });
    const expected=[cfg.colors[4],cfg.colors[5],...cfg.colors].map(rgb=>cfg.pax?rgb?.toUpperCase()||'':'');
    const rows=markers.map(({source,actual,shown},i)=>{
        const ok=source.toUpperCase()===expected[i]&&(expected[i]?shown&&actual===expected[i]:!shown);
        return [i===0?'Current':i===1?'Next':'Cue '+(i-1),expected[i],source,actual,shown,ok?'PASS':'FAIL'];
    });
    writeFileSync('browser-markers.tsv','Cue\tExpected\tAttribute\tRendered RGB\tShown\tOutcome\n'+rows.map(row=>row.join('\t')).join('\n')+'\n');
    check(rows.length===29&&rows.every(row=>row.at(-1)==='PASS'),
        cfg.pax?'All 27 cue markers plus Current and Next match the authored RGB values':'Original Classic cues have no added marker accents');
    await until(()=>document.activeElement===document.querySelector('#grid').children[24],'focus on the first newly shown cue');
    // In normal runs the original immediate measurement and equality assertion
    // remain in place. No delay or re-baselining on a moved page is allowed.
    const pre=[await cueState()];
    if(settled){
        for(let i=0;i<12;i++)pre.push(await observePaint());
        if(!heldStatus)throw Error('Status hold was lost');
    }
    const browsing=pre.at(-1);
    const polls=await read(()=>performance.getEntriesByType('resource').filter(e=>e.name.endsWith('/command')).length);
    if(settled){
        if(polls!==browsing.polls)throw Error('A command completed while the local status read was held');
        await resumeStatusRead();
    }
    await until(before=>performance.getEntriesByType('resource').filter(e=>e.name.endsWith('/command')).length>before,
        'a completed passive status refresh',polls);
    const polled=await cueState();
    const post=[polled,await observePaint(),await observePaint()];
    if(settled){
        for(let i=0;i<3;i++){
            await until(before=>performance.getEntriesByType('resource').filter(e=>e.name.endsWith('/command')).length>before,
                'another passive status refresh',post.at(-1).polls);
            post.push(await cueState(),await observePaint(),await observePaint());
        }
    }
    const verdict=evaluateRefresh(refreshMode,cfg.pax,pre,post);
    const outlines=[...pre,...post].map(state=>checkOutline(state,cfg.pax,activation));
    writeFileSync('browser-refresh.json',JSON.stringify({verdict,pre,post,activation,outlines},null,2)+'\n');
    const focusShot=await request('Page.captureScreenshot',{format:'png',fromSurface:true,captureBeyondViewport:false});
    writeFileSync('focus-after.png',Buffer.from(focusShot.data,'base64'));
    check((!cfg.pax||browsing.scroll>0&&!browsing.visible)&&browsing.scroll===polled.scroll&&browsing.page===polled.page,
        'Passive status refresh preserves browsing position after Show more cues');
    check(verdict.outcome===(settled?'DIAGNOSTIC PASS':'PASS'),
        'Cue 25 remains focused and visible, cue 5 stays live and rendered positions remain exact ('+refreshMode+')');
    check(outlines.every(row=>row.pass),'All four edges of the keyboard focus indicator fit after '+activation+' expansion');
    if(!cfg.pax)await top(); // Classic has a single page scroller.
    const previous=await cueState();
    await click('button[data-cmd="previous"]');
    await navigation('Previous after Show more cues',4,previous,'previous');
    await shot('previous');
    await contrastView('operator-contrast');
    await numbered(25);
    await shot('numbered');
    await numbered(5);
    if(cfg.pax){
        // Browse below the live verse with a wheel, then rely only on the product
        // to reveal the chorus. No positioning action after the command.
        const center=await read(()=>{
            const r=document.querySelector('#cueList').getBoundingClientRect();
            return {x:r.left+r.width/2,y:r.top+r.height/2};
        });
        await wheel(center.x,center.y,1200);
    }
    const beforeNext=await cueState();
    if(cfg.pax)check(!beforeNext.visible,'The next operation starts with the cue list browsed ahead');
    await click('button[data-cmd="next"]');
    await navigation('Next after browsing ahead',6,beforeNext,'next');
    await numbered(4);
    await click('#blackout');
    await until(()=>document.querySelector('#blackout').getAttribute('aria-pressed')==='true','local blackout');
    await top();await shot('blackout');
    await click('#blackout');
    await until(()=>document.querySelector('#blackout').getAttribute('aria-pressed')==='false','blackout release');
    await resize(390,844);
    await numbered(27,false);
    await numbered(4,false);
    await top();
    await click('#disconnect');
    await until(()=>document.querySelector('#workspace').hidden&&!document.querySelector('#key').value,'operator disconnect');
    await typeToken(cfg.monitor);
    await until(()=>!document.querySelector('#workspace').hidden&&document.querySelector('#controls').hidden,'read-only monitor');
    await top();await shot('monitor');
    await resize(390,844);await shot('monitor-phone');
    await resize(320,640);await shot('monitor-small');await resize(390,844);
    check(await read(()=>!document.querySelector('#grid').children.length&&document.querySelector('#controls').hidden&&
        !document.querySelector('#workspace [data-mark]')&&document.querySelector('#badge').textContent==='Monitor'),
        'Monitor mode removed operator controls and group markers');
    await click('#disconnect');
    await key('Tab',9,8);
    await until(()=>document.activeElement.id==='mode','Shift+Tab to mode');
    await key('ArrowDown',40);
    await until(()=>document.querySelector('#mode').value==='picture','picture selection via keyboard');
    await typeToken(cfg.picture);
    await until(()=>document.querySelector('#picture').naturalWidth>0,'audience preview');
    await top();await shot('picture-phone');
    await resize(1366,768);await shot('picture');await resize(390,844);
    await click('#disconnect');
    await navigate(cfg.team+'#'+cfg.volunteer,'#page');
    await until(()=>!document.querySelector('#page').hidden&&!!document.querySelector('.accept'),'volunteer schedule');
    await top();await shot('team-phone');
    await resize(320,640);await shot('team-small');
    await resize(768,1024);await shot('team-tablet');
    await resize(880,680);await top();await shot('team-breakpoint');
    await resize(1366,768);await top();await shot('team');
    await contrastView('team-contrast');
    await click('button[aria-label^="Decline "]');
    await until(()=>!!document.querySelector('.reason:not([hidden]) input'),'optional decline reason');
    await key('Escape',27);
    await until(()=>!document.querySelector('.reason:not([hidden]) input'),'decline cancellation');
    await click('.accept');
    await until(()=>!!document.querySelector('.Accepted'),'fictional role response');
    await resize(390,844);
    await click('details.entry summary');
    await until(()=>!!document.querySelector('details[open] pre'),'service chart');
    await reveal('details[open]');await shot('team-chart-phone');
    await click('#jump');
    await until(()=>document.activeElement.id==='availability','keyboard focus on availability');
    await shot('team-availability-phone');
    await dateInput('from','01242027');
    await dateInput('to','01122027');
    await click('#add');
    await until(()=>document.activeElement.id==='to'&&document.querySelector('#formStatus').className==='error','date validation');
    check(await read(()=>document.querySelector('#to').getAttribute('aria-invalid')==='true'&&
        document.querySelector('#to').getAttribute('aria-describedby')==='formStatus'),'Invalid date is linked to its inline explanation');
    await reveal('#availability');await shot('team-date-error-phone');
    await click('#why');await request('Input.insertText',{text:'Family trip'});
    await dateInput('to','02022027');
    check(await read(()=>!document.querySelector('#to').hasAttribute('aria-invalid')&&!document.querySelector('#formStatus').textContent),
        'Correcting the date clears the range error before submission');
    await resize(320,640);await reveal('#availability');await shot('team-availability-small');
    await click('#add');
    await until(()=>!!document.querySelector('#away button')&&!document.querySelector('#from').value,'saved fictional date range');
    await reveal('#availability');await shot('team-days-saved-small');
    await click('#away button');
    await until(()=>!document.querySelector('#away button')&&document.activeElement.id==='availability','days away removed');
    check(await read(()=>document.querySelectorAll('#away .line').length===0),'Keyboard date editing, invalid range feedback, save and removal');
    check(blocked===0,'No page request left the two loopback origins');
    check(failures===0,total+' browser captures passed text contrast, layout, key target size and accessible name checks');
} catch(error) {
    console.error(redact(error.message));process.exitCode=1;
} finally {
    awaitStatus=false;
    if(heldStatus)await resumeStatusRead().catch(()=>{});
    if(browser.exitCode===null){
        await Promise.race([request('Browser.close',{},true).catch(()=>{}),pause(800)]);
        await Promise.race([done,pause(2200)]);
        if(browser.exitCode===null)browser.kill();
    }
    reject.close();
    for(const job of requests.values())clearTimeout(job.timer);
}
