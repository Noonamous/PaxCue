// Supplemental check. The original immediate position comparison is independent.
// A pointer does not necessarily paint a ring. Leave room for the keyboard ring
// at that same location. Measure any larger outline requested by the browser.
export function checkOutline(sample,pax,activation){
    if(!['pointer','enter','space'].includes(activation))throw Error('Unknown expansion input');
    const ring=sample.ring;
    if(sample.focusIndex!==24||!ring)return {pass:false,reason:'Missing cue 25'};
    const {left,right,top,bottom,width,offset,painted,box}=ring;
    const space=Math.max(pax?4:5,width+offset);
    const gaps=[box.left-left-space,right-box.right-space,box.top-top-space,bottom-box.bottom-space];
    const fits=gaps.every(v=>Number.isFinite(v)&&v>=0);
    const drawn=activation==='pointer'||(painted===true&&width>0);
    return {pass:fits&&drawn,space,gaps,drawn};
}
