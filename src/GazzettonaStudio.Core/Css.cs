namespace GazzettonaStudio.Core;

/// <summary>Стили вёрстки. Тема задаётся классом theme-* на странице, шапка — классом mh-*.</summary>
internal static class Css
{
    public const string Base = """
@page{size:A4;margin:0}
*{box-sizing:border-box}
html,body{margin:0}
body{background:#E7E9EC;padding:20px 0 48px;-webkit-print-color-adjust:exact;print-color-adjust:exact}
.page{width:210mm;height:297mm;margin:0 auto 20px;padding:11mm 12mm 12mm;background:var(--paper);color:var(--ink);font-family:var(--font-body);display:flex;flex-direction:column;gap:3.5mm;overflow:hidden;box-shadow:0 4px 16px rgba(0,0,0,.12);position:relative}
.running{display:flex;justify-content:space-between;font-family:var(--font-kicker);font-size:8pt;letter-spacing:.06em;text-transform:uppercase;border-bottom:var(--rule);padding-bottom:1.5mm}
.grid{position:relative;flex:1;min-height:0;display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:4.5mm 5mm;grid-auto-flow:row dense;align-content:start;overflow:hidden}
.block{grid-column:span var(--span);min-width:0;display:flex;flex-direction:column;gap:1.6mm;padding-bottom:3mm;border-bottom:var(--rule-thin)}
.kicker{font-family:var(--font-kicker);font-size:8pt;font-weight:700;letter-spacing:.12em;text-transform:uppercase;color:var(--accent)}
.headline{margin:0;font-family:var(--font-head);font-weight:var(--head-weight);font-size:15pt;line-height:1.08}
.span-2 .headline{font-size:19pt}
.span-3 .headline{font-size:24pt}
.lead .headline{font-size:30pt;text-align:var(--lead-align)}
.body{font-size:9.5pt;line-height:1.38;text-align:justify;hyphens:auto}
.span-2 .body{column-count:2;column-gap:5mm}
.span-3 .body{column-count:3;column-gap:5mm}
.body p{margin:0 0 1.4mm}
.img{margin:0;height:38mm;background:#D9D1C1;overflow:hidden}
.span-2 .img{height:55mm}
.span-3 .img{height:75mm}
.img img{width:100%;height:100%;object-fit:cover;display:block}
.editable [data-field]{outline:none;border-radius:2px;min-height:1em}
.editable [data-field]:empty::before{content:attr(data-ph);color:#9A9184;font-style:italic}
.editable [data-field]:hover,.editable [data-field]:focus{background:rgba(43,108,219,.07)}
.editable .block{cursor:text}
.block.selected{outline:2px solid #2B6CDB;outline-offset:1.5mm}
.block.warn-overflow{box-shadow:inset 0 -4px 0 #C77700;background-color:rgba(253,231,199,.55)}
.block.warn-empty{outline:1px dashed #C77700;outline-offset:1mm}
.block.selected.warn-empty{outline:2px solid #2B6CDB}
.xw{display:grid;width:100%;border:1.5px solid var(--ink);margin:1mm 0;background:#fff}
.xw i{position:relative;aspect-ratio:1;border:.4px solid var(--ink);font-style:normal}
.xw i.b{background:var(--ink)}
.xw .n{position:absolute;top:.2mm;left:.4mm;font:600 5pt/1 Inter,sans-serif;color:#111}
.xw .l{position:absolute;inset:0;display:flex;align-items:center;justify-content:center;font:700 7pt/1 Inter,sans-serif;color:#111}
.clues{font-size:7.5pt;line-height:1.3;column-count:2;column-gap:4mm}
.clues b{display:block;margin:1mm 0 .5mm;font-size:8pt}
.clues span{display:block;break-inside:avoid}
.sdk{display:grid;grid-template-columns:repeat(9,1fr);width:100%;max-width:64mm;margin:1mm auto;border:2px solid var(--ink);background:#fff}
.sdk i{aspect-ratio:1;display:flex;align-items:center;justify-content:center;border:.4px solid #999;font:600 9pt/1 Inter,sans-serif;color:#111;font-style:normal}
.sdk i.r{border-right:1.5px solid var(--ink)}
.sdk i.d{border-bottom:1.5px solid var(--ink)}
.grid.free{display:block;overflow:visible}
.grid.free .block{position:absolute;overflow:hidden;padding:1mm 1.5mm 2mm;background:var(--paper);border-bottom:0;transform-origin:center}
.grid.free .block .img{height:auto;flex:1 1 30mm;min-height:12mm}
.editable .grid.free{background-image:linear-gradient(rgba(43,108,219,.06) 1px,transparent 1px),linear-gradient(90deg,rgba(43,108,219,.06) 1px,transparent 1px);background-size:5mm 5mm}
.editable .grid.free .block{outline:1px dashed rgba(43,108,219,.3)}
.gz-move{position:absolute;left:0;right:0;top:0;height:5mm;cursor:move;background:rgba(43,108,219,.14);display:none;z-index:5}
.gz-size{position:absolute;right:0;bottom:0;width:4mm;height:4mm;cursor:nwse-resize;background:#2B6CDB;display:none;z-index:5}
.block:hover>.gz-move,.block.selected>.gz-move,.block:hover>.gz-size,.block.selected>.gz-size{display:block}
.block.dragging{opacity:.85;box-shadow:0 6px 20px rgba(0,0,0,.25)}
.answers .ans-title{font-size:8pt;font-weight:700;margin-top:1.5mm}
.answers .xw{max-width:70mm}
.answers .xw .n{display:none}
.answers .xw .l{font-size:5.5pt}
.answers .sdk{max-width:40mm}
.answers .sdk i{font-size:6pt}
@media print{
 body{background:none;padding:0}
 .page{margin:0;box-shadow:none;break-after:page}
 .gz-move,.gz-size{display:none!important}
 .grid.free{background:none}
 .grid.free .block{outline:none}
 .block.selected,.block.warn-overflow,.block.warn-empty{outline:none;box-shadow:none;background-color:transparent}
 [data-field]:empty{display:none}
}
""";

    public const string Themes = """
.theme-classica{--paper:#FBF8F1;--ink:#1F1A14;--accent:#1F1A14;--font-head:'Old Standard TT',Georgia,serif;--font-body:'Old Standard TT',Georgia,serif;--font-kicker:'Old Standard TT',Georgia,serif;--head-weight:700;--rule:3px double #1F1A14;--rule-thin:1px solid #1F1A14;--lead-align:center}
.theme-classica .grid{column-gap:6mm}
.theme-moderna{--paper:#FFFFFF;--ink:#1B1B1B;--accent:#9E1B1B;--font-head:'Playfair Display',Georgia,serif;--font-body:Inter,'Segoe UI',sans-serif;--font-kicker:Inter,'Segoe UI',sans-serif;--head-weight:700;--rule:2px solid #9E1B1B;--rule-thin:1px solid #DDDDDD;--lead-align:left}
.theme-moderna .body{font-size:9pt;line-height:1.5;color:#333;text-align:left}
.theme-tabloid{--paper:#FFFFFF;--ink:#111111;--accent:#C8102E;--font-head:Oswald,Impact,sans-serif;--font-body:Inter,'Segoe UI',sans-serif;--font-kicker:Oswald,Impact,sans-serif;--head-weight:700;--rule:4px solid #C8102E;--rule-thin:0;--lead-align:left}
.theme-tabloid .headline{text-transform:uppercase;line-height:.95}
.theme-tabloid .lead .headline{font-size:44pt}
.theme-tabloid .block{border-top:4px solid #C8102E;padding-top:2mm}
.theme-tabloid .kicker{background:#FFD400;color:#111;align-self:flex-start;padding:0 1.5mm;letter-spacing:.06em}
.theme-tabloid .body{text-align:left}
""";

    public const string Mastheads = """
.mh{color:var(--ink)}
.mh-classica{font-family:'Old Standard TT',Georgia,serif;display:flex;flex-direction:column;gap:2mm}
.mh-classica .mh-folio{display:flex;justify-content:space-between;font-size:8pt;letter-spacing:.06em;text-transform:uppercase}
.mh-classica .mh-title{font-family:UnifrakturMaguntia,'Old Standard TT',serif;font-size:46pt;line-height:1;text-align:center}
.mh-classica .mh-rule{display:flex;justify-content:space-between;border-top:3px double #1F1A14;border-bottom:1px solid #1F1A14;padding:1mm 0;font-size:8.5pt;font-style:italic}
.mh-moderna{display:flex;align-items:center;gap:6mm;border-bottom:2px solid #9E1B1B;padding-bottom:4mm;font-family:Inter,'Segoe UI',sans-serif}
.mh-moderna .mh-logo{width:22mm;height:22mm;flex-shrink:0;background:#9E1B1B;color:#fff;display:flex;align-items:center;justify-content:center;font-family:'Playfair Display',serif;font-style:italic;font-weight:900;font-size:44pt;line-height:1}
.mh-moderna .mh-text{display:flex;flex-direction:column;gap:1.2mm}
.mh-moderna .mh-title{font-family:'Playfair Display',serif;font-style:italic;font-weight:700;font-size:40pt;line-height:1}
.mh-moderna .mh-sub{font-size:8.5pt;letter-spacing:.18em;text-transform:uppercase;color:#9E1B1B;font-weight:600}
.mh-moderna .mh-motto{font-size:8.5pt;color:#555}
.mh-tabloid{display:flex;align-items:center;gap:6mm;font-family:Oswald,Impact,sans-serif;text-transform:uppercase}
.mh-tabloid .mh-box{background:#C8102E;color:#fff;padding:1.5mm 6mm 3mm;transform:rotate(-1.5deg);display:flex;flex-direction:column}
.mh-tabloid .mh-pre{font-size:12pt;font-weight:500;letter-spacing:.1em}
.mh-tabloid .mh-title{font-size:58pt;font-weight:700;line-height:.9}
.mh-tabloid .mh-side{display:flex;flex-direction:column;gap:1mm;font-size:10pt;font-weight:500;line-height:1.15}
.mh-tabloid .mh-flag{background:#FFD400;padding:.5mm 2mm;align-self:flex-start}
.mh-tabloid .mh-red{color:#C8102E}
.mh-meteo{font-size:8pt;font-style:italic}
.mh-classica .mh-meteo{text-align:center;margin-top:-1mm}
.mh-moderna .mh-meteo{color:#555;font-style:normal}
.mh-tabloid .mh-meteo{text-transform:none;font-family:Inter,'Segoe UI',sans-serif;font-size:8.5pt;font-weight:500}
""";

    /// <summary>Поверх любой темы: всё чёрным по белому, заливки убраны — экономит чернила и читается на любом принтере.</summary>
    public const string BlackWhite = """
.page{--paper:#fff!important;--ink:#000!important;--accent:#000!important;background:#fff!important;color:#000!important}
.page *{color:#000!important;border-color:#000!important;text-shadow:none!important;box-shadow:none!important}
.page .kicker,.page .mh-flag{background:none!important}
.page .mh-logo,.page .mh-box{background:#fff!important;border:2px solid #000!important}
.page .img{background:#fff!important;border:.3mm solid #000}
.page img{filter:grayscale(1) contrast(1.08)}
.page .xw i.b{background:#000!important}
.page .xw,.page .sdk{background:#fff!important}
.grid.free .block{background:#fff!important}
""";
}
