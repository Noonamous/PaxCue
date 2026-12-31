// Offline policy checks only. No browser, app, network, private data or DOM.
import assert from 'node:assert/strict';
import { evaluateRefresh, isStatusRead } from './RefreshCheck.mjs';

const remote='http://127.0.0.1:8000/';
const read={url:remote+'command',method:'POST',postData:JSON.stringify({command:'status'})};
assert.equal(isStatusRead(remote,read),true);
for(const change of [
    {url:'http://127.0.0.1:8001/command'}, {url:remote+'team'}, {method:'GET'},
    {postData:'{'}, {postData:null}, {postData:undefined},
    ...['take','previous','next','blackout','timer-add','clear-slide'].map(command=>({postData:JSON.stringify({command})}))
])assert.equal(isStatusRead(remote,{...read,...change}),false);
console.log('PASS  Only a matching operator status read qualifies for the diagnostic hold');

const state = (ms, polls, page, extra={}) => ({
    ms, polls, page, scroll:0, focusIndex:24, focusVisible:true,
    cue:5, count:27, visible:false, ...extra
});

// Reproduce review.4's observed Classic Edge timing. The fixture's live and
// focused cue identities remain fixed. This is not new browser evidence.
const initial=state(1,5,672);
const before=[initial,state(60,5,672),state(92,5,678),state(124,5,678),state(155,5,678)];
const after=[state(405,6,678),state(1461,7,678),state(2448,8,678),state(3437,9,678)];
let total=0;
function expect(name, mode, pax, pre, post, expected) {
    const result=evaluateRefresh(mode,pax,pre,post);
    assert.equal(result.outcome,expected,name);
    console.log('PASS  '+name);
    total++;
    return result;
}
expect('original immediate comparison still fails on the six-pixel change',
    'normal',false,[initial],after,'FAIL');
const diagnostic=expect('movement before the response can only yield a diagnostic result',
    'settled',false,before,after,'DIAGNOSTIC PASS');
assert.equal(diagnostic.preResponseMovement,true);
expect('stable Classic page and cue','normal',false,[before.at(-1)],after,'PASS');
expect('normal cannot substitute later focus measurements','normal',false,before,after,'FAIL');
expect('one passive reply is insufficient for diagnostic evidence','settled',false,before,after.slice(0,1),'FAIL');
expect('a single sample taken four replies later is insufficient','settled',false,before,after.slice(-1),'FAIL');
expect('reply observations must be chronological','settled',false,before,[after[0],after[2],after[1],after[3]],'FAIL');
expect('a reply during focus sampling invalidates isolation','settled',false,
    before.map((x,i)=>i===2?{...x,polls:6}:x),after,'FAIL');
expect('last focus observations must agree','settled',false,
    before.map((x,i)=>i===3?{...x,page:677}:x),after,'FAIL');
expect('no completed refresh','normal',false,[initial],[{...initial,ms:100}],'FAIL');
for(const [name,change] of [
    ['one CSS pixel of page drift',{page:679}],
    ['fractional page movement',{page:678.125}],
    ['nested list movement',{scroll:1}],
    ['focus loss',{focusIndex:-1}],
    ['focus on a different cue',{focusIndex:23}],
    ['focused cue offscreen',{focusVisible:false}],
    ['an unintended take',{cue:25}],
    ['a missing row',{count:26}]
]){
    const changed=after.map((x,i)=>i===1?{...x,...change}:x);
    expect(name+' after initial paint','normal',false,[before.at(-1)],changed,'FAIL');
    expect(name+' across controlled replies','settled',false,before,changed,'FAIL');
}
const inner=v=>({...v,scroll:418,page:0});
expect('Pax keeps independent list offset','normal',true,[inner(initial)],after.map(inner),'PASS');
expect('Pax must have browsed beyond the live tile','normal',true,
    [{...inner(initial),visible:true}],after.map(inner),'FAIL');
expect('Pax must have a nonzero list offset','normal',true,[before.at(-1)],after,'FAIL');
expect('Pax list cannot move one pixel during status updates','settled',true,
    before.map(inner),after.map((r,i)=>({...inner(r),scroll:i===2?419:418})),'FAIL');
console.log(total+' offline refresh checks. Browser runs are still required.');
