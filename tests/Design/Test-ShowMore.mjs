// Offline exercise of the exact embedded Show more handler. No browser, network,
// real DOM, timer, status service or secret. The stub cannot prove native scrolling.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';
import { checkOutline } from './FocusCheck.mjs';
const source=readFileSync(new URL('../../Studio.Core/WebControl.cs',import.meta.url),'utf8');
const paxStyle=readFileSync(new URL('../../Studio.Core/OperatorWeb.cs',import.meta.url),'utf8');
const script=source.match(/<script nonce="__NONCE__">([\s\S]+?)<\/script>/)[1];
assert.match(source,/\.cue,#more\{scroll-margin-block:8px\}/);
assert.match(source,/<h2 tabindex="-1">Cues<\/h2>/);
assert.match(paxStyle,/#workspace\.operating \.cue,#workspace\.operating #more\{scroll-margin-top:55px\}/);
assert.match(paxStyle,/overscroll-behavior:contain;padding:0 8px 8px/);

function exercise(count,disabled,expected){
    const events=[],nodes=new Map();
    class Control{
        children=[];dataset={};value='';validity={valid:true};classList={toggle(){}};
        style={setProperty:(k,v)=>{this.style[k]=v;}};
        addEventListener(){}
        replaceChildren(...items){this.children=items;}
        append(...items){this.children.push(...items);}
        hasAttribute(){return false;}
        querySelector(q){assert.equal(q,'h2');return node('heading');}
        focus(options){
            assert.equal(options.preventScroll,true);
            assert.ok(!this.disabled&&!this.hidden);
            document.activeElement=this;events.push('focus');
        }
        scrollIntoView(options){
            assert.equal(this,document.activeElement);
            assert.deepEqual({...options},{behavior:'instant',block:'nearest',inline:'nearest'});
            events.push('reveal');
        }
    }
    function node(id){if(!nodes.has(id))nodes.set(id,new Control());return nodes.get(id);}
    const document={getElementById:node,createElement:()=>new Control(),querySelectorAll:()=>[]};
    const data={Ok:true,CanControl:true,Cues:Array.from({length:count},(_,i)=>({
        Index:i+1,OccurrenceKey:'cue'+i,Live:i===4,Disabled:disabled(i+1),Title:'Example '+(i+1),
        SectionColor:i%2?'#225599':'#FF5500'
    }))};
    const read=runInNewContext(script+'\n(()=>render(data))',{document,data,setInterval(){},
        fetch(){throw Error('Unexpected request');}});
    read();
    const grid=node('grid'),live=grid.children[4];
    assert.equal(grid.children.length,24);
    assert.equal(live.className,'cue live');
    assert.deepEqual(events,[]);
    node('more').onclick();
    assert.equal(grid.children.length,Math.min(48,count));
    assert.equal(document.activeElement,typeof expected==='number'?grid.children[expected-1]:node(expected));
    assert.deepEqual(events,['focus','reveal']);
    const focused=document.activeElement;
    for(let i=0;i<5;i++)read();
    assert.equal(document.activeElement,focused);
    assert.equal(grid.children[4],live);
    assert.equal(live.className,'cue live');
    assert.equal(grid.children[24].children[0].children[0].style['--group'],'#FF5500');
    assert.deepEqual(events,['focus','reveal']);
}
exercise(27,()=>false,25);
exercise(27,n=>n===25,26);
exercise(27,n=>n>=25,'heading');
exercise(60,n=>n>=25&&n<=48,'more');
console.log('PASS  Embedded expansion uses explicit focus and one instant reveal. Disabled cues, live identity, marker color and five passive renders checked.');

for(const pax of [false,true]){
    const bottom=pax?667.40625:768;
    const width=pax?2:3,offset=2;
    const historical=pax?667.21875:768.484375;
    const ring={left:0,right:480,top:pax?55:0,bottom,width,offset,painted:true,
        box:{left:8,right:472,top:bottom-110,bottom:historical}};
    const check=(change={},mode='enter',override={})=>checkOutline(
        {focusIndex:24,ring:{...ring,box:{...ring.box,...change},...override}},pax,mode);
    for(const mode of ['pointer','enter','space']){
        const result=check({},mode);
        assert.equal(result.pass,false);
        assert.equal(result.gaps[3],pax?-3.8125:-5.484375);
        const safe={bottom:bottom-8};
        assert.equal(check(safe,mode).pass,true);
        assert.equal(check(safe,mode,{painted:false}).pass,mode==='pointer');
        for(const clip of [{left:1},{right:479},{top:ring.top+width+offset-.125},
            {bottom:bottom-width-offset+.125}]){
            assert.equal(check({...safe,...clip},mode).pass,false);
        }
        assert.equal(check(safe,mode,{width:9}).pass,false);
    }
}
console.log('PASS  The review.5 clipping fails in both themes. All four edges, fractional clipping, wider outlines and missing keyboard indicators rejected.');
