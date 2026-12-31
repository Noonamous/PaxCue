namespace Studio.Core;

/// <summary>Applied at host startup only. No show, route or output state is kept here.</summary>
public static class OperatorWeb
{
    public static bool UsePax { get; set; }

    // Only canonical authored RGB values may leave this host as swatches.
    // Null keeps the Classic wire response unchanged.
    public static string? Marker(Occurrence? cue) =>
        UsePax && cue?.Color is { Length: 7 } value && value[0]=='#' &&
        value.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEFabcdef".AsSpan()) < 0 ? value : null;

    // These are the operator and volunteer clients of the existing local servers.
    // Presentation images, exported schedules and print layouts never enter here.
    internal static string Remote(string page) => UsePax
        ? Styled(page, Transport).Replace("<section id=\"connection\" aria-label=\"Connect\">",
            "<section id=\"connection\" aria-label=\"Connect\"><h2>Connect to PaxCue</h2>",StringComparison.Ordinal)
        : page;
    internal static string Volunteer(string page) => UsePax ? Styled(page, Schedule) : page;

    private static string Styled(string page,string css) =>
        page.Replace("</style>", Common + css + Contrast + "</style>", StringComparison.Ordinal);

    private const string Common = """
:root{
 --base:#070809;--panel:#17181b;--field:#101113;--control:#1e2023;
 --text:#f1f2f3;--muted:#b4b8bf;--line:#303238;--edge:#474b52;
 --accent:#acd0ff;--live:#ffca98;--error:#ffa6a1;--ink:#101112;
 scrollbar-color:#555b64 var(--base)
}
body{font-family:"Segoe UI Variable Text","Segoe UI",system-ui,sans-serif}
h1,h2,h3{font-family:"Segoe UI Variable Display","Segoe UI",system-ui,sans-serif;font-weight:600}
header{padding-bottom:12px;margin-bottom:18px;border-bottom:1px solid var(--line)}
button{border-radius:32px;background:var(--control);font-weight:500}
input,select{border-color:var(--edge);border-radius:9px}
button:hover:not(:disabled){background:#303238}
button:active:not(:disabled){background:#3e4149}
button.primary:not(:disabled){background:var(--text);color:var(--ink);font-weight:600}
button.primary:hover:not(:disabled){background:white}
button.primary:active:not(:disabled){background:#d8dde4}
input:focus-visible,select:focus-visible,button:focus-visible,summary:focus-visible,a:focus-visible{
 outline:2px solid var(--accent);outline-offset:2px
}
@media(prefers-reduced-motion:no-preference){
 button{transition:background-color 95ms ease-out,border-color 95ms ease-out}
}
""";

    private const string Transport = """
h1 svg{width:25px;height:25px}
#badge{display:inline-flex;align-items:center;gap:7px;line-height:1.3}
#badge[data-connected=true]{color:var(--accent)}
#badge[data-connected=true]::before{content:"";height:8px;width:8px;border-radius:50%;background:currentColor}
#disconnect{color:var(--text);border:1px solid var(--edge);padding:7px 14px}
#connection{max-width:455px;gap:22px}
#connection h2{font-weight:600;font-size:clamp(24px,3vw,32px)}
#stage{background:var(--panel);border-radius:18px;padding:clamp(16px,2vw,28px)}
.current,.upcoming{gap:10px;align-items:center}
#program{color:var(--ink);background:var(--live);padding:2px 12px;border-radius:18px;font-weight:600}
#program.black{background:#672d2b;color:#ffe9e5}
#program[data-idle=true]{background:#303238;color:var(--text)}
#nowName,#nextName{font-weight:600}
#current{margin:clamp(20px,4vh,42px) 0;font-size:clamp(21px,2.7vw,44px);text-wrap:balance}
#next{font-size:clamp(17px,1.84vw,26px);text-wrap:balance}
#upcoming{border-color:var(--edge)}
#timers{margin-top:22px;color:#d7d9df;font-size:15px;font-variant-numeric:tabular-nums}
#transport{margin-top:14px;gap:10px}
#transport button{min-height:48px;font-weight:500;border:1px solid var(--edge);background:var(--base)}
#transport button:hover{background:var(--control)}
#transport button.primary{background:var(--text);color:var(--ink);font-weight:600}
#transport button.primary:hover{background:white}
#transport button[data-cmd=next]::after,#transport button[data-cmd=previous]::before{
 content:"";display:inline-block;vertical-align:.05em;width:.45em;height:.45em;border-top:1.6px solid currentColor;border-right:1.6px solid currentColor
}
#transport button[data-cmd=next]::after{margin-left:.65em;transform:rotate(45deg)}
#transport button[data-cmd=previous]::before{margin-right:.65em;transform:rotate(-135deg)}
#transport #blackout{color:var(--error);border-color:#905954}
#transport #blackout[aria-pressed=true]{color:#fff;background:#813b34}
#feedback{min-height:0;margin:12px 0 0}
#feedback:empty{margin:0}
#seek{margin-top:15px}
#timerTools{border-top:1px solid var(--line);padding-top:14px}
#timerTools button{font-variant-numeric:tabular-nums}
#grid{grid-template-columns:repeat(auto-fill,minmax(min(146px,100%),1fr));gap:10px}
#cueList h2{font-size:21px}
.cue{border-radius:12px;min-height:98px;background:var(--panel);gap:5px}
.cue .meta{font-size:13px}
.cue.live:not(:disabled){background:#251f1a}
.cue.selected:not(:disabled){background:#192431}
[data-mark]::before{content:"";width:.72em;height:.72em;border-radius:.2em;display:inline-block;background:var(--group);margin-right:.55em}
.cue:disabled{text-decoration:line-through}
@media(min-width:840px){
 #workspace.operating{grid-template-columns:minmax(0,1fr) minmax(380px,1fr);column-gap:clamp(20px,2.5vw,40px);row-gap:0}
 #workspace.operating #controls{display:contents}
 #workspace.operating #stage{position:static;grid-column:1;max-height:none;overflow:visible}
 #workspace.operating #controls>:not(#cueList){grid-column:1}
 #workspace.operating #cueList{
  grid-column:2;grid-row:1/7;margin:0;max-height:calc(100vh - 114px);overflow-y:auto;
  scrollbar-width:thin;scrollbar-gutter:stable;overscroll-behavior:contain;padding:0 8px 8px
 }
 #workspace.operating #cueList h2{position:sticky;top:0;background:var(--base);margin:0;padding-bottom:12px;z-index:1}
 #workspace.operating .cue,#workspace.operating #more{scroll-margin-top:55px}
}
@media(max-width:580px){
 body{padding-top:8px}
 header{margin-bottom:12px;padding-bottom:8px}
 #disconnect{padding-inline:10px}
 #current{margin:18px 0}
 #timers{margin-top:16px}
 #transport{gap:8px}
 #transport button{min-height:46px}
 #grid{grid-template-columns:1fr 1fr;gap:8px}
 #cueList h2{font-size:18px}
}
@media(max-width:380px){
 header{gap:5px}
 header .bar{justify-content:space-between;flex:1 1 100%}
}
""";

    private const string Schedule = """
header{margin-bottom:0}
#say:empty{min-height:0}
#say:not(:empty){padding:8px 0}
#live{border-radius:15px;margin:16px 0 28px;gap:8px 16px}
#live .current span,#live .upcoming span{width:48px}
#live .current span{font-weight:600}
#live .when strong{font-size:17px}
#live .upcoming p{color:#d6d9dd}
#network{border-bottom:1px solid #8a4b48;padding:12px 0}
article h2{font-size:clamp(21px,2vw,26px)}
h3{font-size:17px;margin-top:26px}
.assignment{border-top:1px solid var(--line);border-bottom:1px solid var(--line);padding-block:14px;gap:12px 18px}
.assignment+.assignment{border-top:0;margin-top:0}
.choice button{min-width:104px}
.entry,.entry:last-child{border-color:var(--line)}
.entry:has(details[open]){background:var(--field)}
.entry summary,.item{padding-block:14px}
.frame time{color:var(--muted)}
.frame strong{font-size:16px}
.entry .info{padding:0 14px 16px 20px}
pre{background:var(--base);border:1px solid var(--edge);border-radius:10px;line-height:1.55}
#availability{background:var(--panel);padding:clamp(16px,2vw,24px);border-radius:16px}
#availability form{gap:16px}
#availability h2{margin-bottom:14px}
#availability #add{background:transparent;border:1px solid var(--edge)}
#availability #add:hover{background:var(--control)}
@media(min-width:880px){#layout{gap:clamp(25px,4vw,53px)}}
@media(max-width:520px){#live .when{padding-left:58px}.frame strong{flex-basis:55%}}
""";

    private const string Contrast = """
@media(forced-colors:active){
 button,#transport button,input,select{border:1px solid ButtonText}
 #program,.live,.selected{outline:2px solid Highlight;outline-offset:-2px}
 [data-mark]::before{forced-color-adjust:none;border:1px solid CanvasText}
}
""";
}
