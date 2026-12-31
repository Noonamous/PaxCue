// Run inside the page through the private browser control pipe. Inspect the shipped
// DOM and computed colors; do not inject markup, styles or helper elements.
export function measureLayout(){
    const root=document.documentElement, width=root.clientWidth;
    const visible=e=>!!e.getClientRects().length&&e.checkVisibility({opacityProperty:true,visibilityProperty:true});
    const all=[...document.querySelectorAll('button,select,input,textarea,a[href],summary')].filter(visible);
    const name=e=>e.id||e.dataset.cmd||e.tagName.toLowerCase()+(e.classList.length?'.'+[...e.classList].join('.'):'');
    const clipped=all.filter(e=>{
        const r=e.getBoundingClientRect();
        return r.left < -2||r.right>width+2||e.scrollWidth>e.clientWidth+2||e.scrollHeight>e.clientHeight+2;
    }).map(name);
    const unnamed=all.filter(e=>!e.getAttribute('aria-label')&&!e.getAttribute('aria-labelledby')&&
        !e.textContent.trim()&&!e.labels?.length&&!e.title).map(name);
    const targets=all.filter(e=>e.matches('#transport button,#availability input,#availability button,#jump'));
    const small=targets.filter(e=>{
        const {width:w,height:h}=e.getBoundingClientRect();return w<44||h<44;
    }).map(name);

    // WCAG relative luminance based on authored sRGB, before rasterization or
    // antialiasing. Non-solid backgrounds are listed separately for manual review.
    function rgb(value){
        if(!/^rgba?\(/.test(value))return;
        const numbers=value.match(/[\d.]+/g).map(Number);
        return numbers.length===3?[...numbers,1]:numbers;
    }
    function mix(color,base){return base.map((v,i)=>color[i]*color[3]+v*(1-color[3]));}
    function luminance([r,g,b]){
        const linear=v=>v<=.04045?v/12.92:Math.pow((v+.055)/1.055,2.4);
        return .2126*linear(r/255)+.7152*linear(g/255)+.0722*linear(b/255);
    }
    function background(e){
        if(!e)return [255,255,255];
        const s=getComputedStyle(e), fill=rgb(s.backgroundColor);
        if(!fill||s.backgroundImage!=='none'||+s.opacity!==1)return;
        if(fill[3]===1)return fill.slice(0,3);
        const behind=background(e.parentElement);
        if(behind)return mix(fill,behind);
    }
    const hex=rgb=>'#'+rgb.map(v=>Math.round(v).toString(16).padStart(2,'0')).join('');
    const contrast=[],review=[];
    for(const e of document.body.querySelectorAll('*')){
        if(e.closest('button:disabled,input:disabled,select:disabled,script,style,svg,option'))continue;
        if(![...e.childNodes].some(n=>n.nodeType===3&&n.textContent.trim())&&!e.matches('input,select'))continue;
        if(!visible(e))continue;
        const s=getComputedStyle(e),color=rgb(s.color),ground=background(e);
        if(!color||!ground){review.push(name(e));continue;}
        const text=mix(color,ground),a=luminance(text),b=luminance(ground);
        const ratio=(Math.max(a,b)+.05)/(Math.min(a,b)+.05);
        const size=parseFloat(s.fontSize),weight=+s.fontWeight;
        const target=size>=24||(size>=18.66&&weight>=700)?3:4.5;
        contrast.push([name(e),hex(text),hex(ground),size,weight,ratio.toFixed(3),target,ratio>=target?'PASS':'FAIL']);
    }
    return {viewport:innerWidth,width,height:innerHeight,extent:root.scrollWidth,controls:all.length,
        clipped,unnamed,small,contrast,review:[...new Set(review)]};
}
