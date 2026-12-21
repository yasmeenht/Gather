/* ================= GATHER — core ================= */
const $=(s,r=document)=>r.querySelector(s), $$=(s,r=document)=>[...r.querySelectorAll(s)];
const esc=s=>String(s??'').replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
const initials=n=>n.split(' ').map(w=>w[0]).join('').slice(0,2).toUpperCase();
const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
const app=()=>$('#app');

/* ---------- icons ---------- */
const IC={
 cal:'<rect x="3" y="4.5" width="18" height="16" rx="3"/><path d="M8 2.5v4M16 2.5v4M3 10h18"/>',
 wallet:'<path d="M3 7.5A2.5 2.5 0 0 1 5.5 5H19a2 2 0 0 1 2 2v2"/><path d="M3 7.5V17a2.5 2.5 0 0 0 2.5 2.5H19a2 2 0 0 0 2-2V10a1 1 0 0 0-1-1H5.5A2.5 2.5 0 0 1 3 6.5"/><circle cx="16.5" cy="14" r="1.2"/>',
 spark:'<path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/>',
 check:'<path d="M5 12.5l4.5 4.5L19 7.5"/>',
 x:'<path d="M6 6l12 12M18 6L6 18"/>',
 pin:'<path d="M12 21s7-6.2 7-11.5a7 7 0 1 0-14 0C5 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>',
 clock:'<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3.5 2"/>',
 users:'<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.6 3.2-5.5 6.5-5.5s5.9 1.9 6.5 5.5"/><path d="M16 4.7a3.5 3.5 0 0 1 0 6.6M18 14.8c2 .6 3.2 2.3 3.5 5.2"/>',
 vote:'<path d="M4 12l3-8h10l3 8v7a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1z"/><path d="M4 12h5l1 2h4l1-2h5"/><path d="M9 8.5l2 2 4-4"/>',
 camera:'<path d="M4 8h3l1.5-2.5h7L17 8h3a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9a1 1 0 0 1 1-1z"/><circle cx="12" cy="13" r="3.8"/>',
 video:'<rect x="2.5" y="6" width="13" height="12" rx="3"/><path d="M15.5 10.5l6-3.5v10l-6-3.5"/>',
 link:'<path d="M10 14a4.5 4.5 0 0 0 6.4 0l3-3a4.5 4.5 0 0 0-6.4-6.4l-1 1"/><path d="M14 10a4.5 4.5 0 0 0-6.4 0l-3 3a4.5 4.5 0 0 0 6.4 6.4l1-1"/>',
 bell:'<path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/>',
 heart:'<path d="M12 20s-8-4.8-8-10.5A4.5 4.5 0 0 1 12 7a4.5 4.5 0 0 1 8 2.5C20 15.2 12 20 12 20z"/>',
 search:'<circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/>',
 plus:'<path d="M12 5v14M5 12h14"/>',
 arrow:'<path d="M5 12h14M13 6l6 6-6 6"/>',
 back:'<path d="M19 12H5M11 6l-6 6 6 6"/>',
 star:'<path d="M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.9L12 17l-5.2 2.7 1-5.9L3.5 9.7l5.9-.8z"/>',
 lock:'<rect x="4.5" y="10.5" width="15" height="10" rx="3"/><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5"/>',
 gift:'<rect x="3.5" y="9" width="17" height="11" rx="2"/><path d="M12 9v11M3.5 13h17M12 9c-3 0-5-1-5-3a2 2 0 0 1 3.5-1.3C11.5 6 12 9 12 9zM12 9c3 0 5-1 5-3a2 2 0 0 0-3.5-1.3C12.5 6 12 9 12 9z"/>',
 map:'<path d="M9 4L3 6.5v13.5l6-2.5 6 2.5 6-2.5V4l-6 2.5z"/><path d="M9 4v13.5M15 6.5V20"/>',
 compass:'<circle cx="12" cy="12" r="9"/><path d="M15.5 8.5l-2 5-5 2 2-5z"/>',
 home:'<path d="M3.5 11L12 4l8.5 7"/><path d="M5.5 9.5V20h13V9.5"/>',
 food:'<path d="M7 3v8M4.5 3v5a2.5 2.5 0 0 0 5 0V3M7 11v10M17 21V3c-2.5 1-4 4-4 8h4"/>',
 run:'<circle cx="14.5" cy="5" r="2"/><path d="M7 21l3.5-7 3 2.5L15 21M8 11l3-3 3.5 1.5 2.5 4M10.5 14l-1-3.5"/>',
 bank:'<path d="M3 10l9-6 9 6M5 10v9M9.5 10v9M14.5 10v9M19 10v9M3 20h18"/>',
 user:'<circle cx="12" cy="8" r="4"/><path d="M4 21c.7-4 3.8-6 8-6s7.3 2 8 6"/>',
 gear:'<circle cx="12" cy="12" r="3"/><path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M18.7 5.3l-2.1 2.1M7.4 16.6l-2.1 2.1"/>',
 flag:'<path d="M5 21V4M5 4h11l-2 4 2 4H5"/>',
 chart:'<path d="M4 20V10M10 20V4M16 20v-8M22 20H2"/>',
 grid:'<rect x="3.5" y="3.5" width="7" height="7" rx="2"/><rect x="13.5" y="3.5" width="7" height="7" rx="2"/><rect x="3.5" y="13.5" width="7" height="7" rx="2"/><rect x="13.5" y="13.5" width="7" height="7" rx="2"/>',
 upload:'<path d="M12 16V4M7 9l5-5 5 5M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3"/>',
 trash:'<path d="M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13"/>',
 eye:'<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
 copy:'<rect x="8.5" y="8.5" width="12" height="12" rx="3"/><path d="M15.5 8.5V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v7.5a2 2 0 0 0 2 2h2.5"/>',
 tag:'<path d="M3 12.5V4h8.5L21 13.5 13.5 21z"/><circle cx="7.5" cy="8.5" r="1.3"/>',
 mic:'<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5V21"/>',
 mail:'<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M3.5 7l8.5 6 8.5-6"/>',
 ext:'<path d="M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>',
 mountain:'<path d="M2.5 20L9 8l4 7 2.5-4 6 9z"/>',
 sun:'<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2.5M12 19v2.5M2.5 12H5M19 12h2.5M5.3 5.3l1.8 1.8M16.9 16.9l1.8 1.8M18.7 5.3l-1.8 1.8M7.1 16.9l-1.8 1.8"/>',
 moon:'<path d="M20 14.5A8.5 8.5 0 0 1 9.5 4 8.5 8.5 0 1 0 20 14.5z"/>',
 ticket:'<path d="M3 8a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2a2 2 0 0 0 0 4v2a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-2a2 2 0 0 0 0-4z"/><path d="M14 6v12" stroke-dasharray="2 3"/>',
 shield:'<path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z"/>',
 dots:'<circle cx="5" cy="12" r="1.3"/><circle cx="12" cy="12" r="1.3"/><circle cx="19" cy="12" r="1.3"/>',
 shuffle:'<path d="M3 7h3c4 0 5 10 9 10h6M3 17h3c1.4 0 2.4-1.4 3.2-3M15 7h6M18 4l3 3-3 3M18 14l3 3-3 3"/>'
};
const icon=(n,c='')=>`<svg class="ic ${c}" viewBox="0 0 24 24" aria-hidden="true">${IC[n]||''}</svg>`;

/* ---------- photography ---------- */
/* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
const PH={
 terrace:['1789758489863-025070bc5b75','table','#ffb88a','#e0603a'],
 mezze:['1542528180-0c79567c66de','table','#ffd08a','#e07a2a'],
 falafel:['1768812910769-d037b90aee77','table','#c9e08a','#5d9a3a'],
 dips:['1783455442171-16dbde079c53','table','#ffb0b8','#c83a5a'],
 mideast:['1785734290864-eca98549d0b6','table','#ffc98a','#b8541f'],
 platter:['1743674453093-592bed88018e','table','#9fd8c0','#2a8a6a'],
 cafe:['1710880694444-970aaf7e7f97','cafe','#e8d5b8','#a07040'],
 icedcoffee:['1706306688486-33506b105452','cafe','#d9c3f5','#7a52c8'],
 coffee2:['1702234844718-5f4f77a93baa','cafe','#f0cfa0','#b06a2a'],
 hike1:['1599828586134-fbaff96c63d5','hills','#9fd0ff','#3a6ac8'],
 hike2:['1619133958778-69d3150a1ae6','sunset','#ffc080','#d85a3a'],
 hike3:['1608972601286-f8efa720c1d4','hills','#b8e0ff','#4a8ad8'],
 hike4:['1461870083782-4d7b4f364728','forest','#a6e0b0','#2a7a4a'],
 desert1:['1558985040-ed4d5029dd50','desert','#ffcf9a','#d0683a'],
 desert2:['1672656026234-250302c8672c','desert','#ffd8a8','#c8703a'],
 desert3:['1574681088324-6f9f67e0bb44','desert','#f0b88a','#a8502a'],
 desertnight:['1612892483236-52d32a0e0ac1','night','#4a3a9a','#14143a'],
 ruins1:['1659696737726-0ada03679e26','ruins','#f0d8a8','#b08a4a'],
 ruins2:['1680423139832-49a9b706fb00','ruins','#f4e0b4','#c09a52'],
 ruins3:['1597424868084-872f06020714','ruins','#e8c890','#a8803a'],
 ruins4:['1633788408868-72d2e22c5449','ruins','#e0d0b0','#8a7448'],
 amman1:['1630158922952-a92c88afbc4c','city','#f0dcc0','#c08a58'],
 amman2:['1607700233797-8b4cdabbc936','city','#ffe0b0','#d4903a'],
 mural:['1635326666604-a724593f3468','city','#c8b8ff','#6a4ad8'],
 skyline:['1627734633024-867b54f26e1f','city','#f8d8a8','#b8683a'],
 games1:['1629760946220-5693ee4c46ac','games','#ffe08a','#e0a020'],
 games2:['1677094365560-9f88ce594e7c','games','#ffc0b0','#d85a3a'],
 bowl1:['1545056453-f0359c3df6db','bowl','#a8b8ff','#3347ff'],
 bowl2:['1538511059256-46e76f13f071','bowl','#ffb0d8','#c83a8a'],
 bowl3:['1553190920-a9c7432283e6','bowl','#8ae0d0','#1a8a7a'],
 deadsea:['1529066516367-36973222c957','water','#9fe0f0','#2a8ab0'],
 museum1:['1554907984-15263bfd63bd','museum','#f0e0c8','#b09068'],
 museum2:['1518998053901-5348d3961a04','museum','#d8d0f8','#7a68c8'],
 museum3:['1569783721854-33a99b4c0bae','museum','#f8d0c0','#c86a4a'],
 friends1:['1582298538104-fe2e74c27f59','friends','#ffd88a','#e08a2a'],
 friends2:['1511988617509-a57c8a288659','friends','#ffb8c8','#c83a6a'],
 friends3:['1491438590914-bc09fcaaf77a','friends','#b8d8ff','#3a7ad8'],
 friends4:['1681641095463-b4d3693a0ee3','friends','#c8f0d0','#3a9a5a'],
 market1:['1759250452675-030ce474d9db','market','#ffc88a','#d0602a'],
 market2:['1674227051125-4b0d5184cf9f','market','#f0b0a0','#b8402a'],
 lanterns:['1769717476849-672b259cf7df','market','#ffe090','#d0801a'],
 picnic:['1625283518288-00362afc8663','picnic','#b8f0b0','#3a9a3a'],
 picnic2:['1635179850458-333c83d91671','picnic','#f0e8a0','#a89a2a'],
 castle:['1689423685716-89f5e25eaed6','castle','#a8d8a0','#2a6a3a'],
 forest:['1603657714969-5d9d77a4a4f9','forest','#b0e0b8','#2a7a4a'],
 valley:['1763910495966-7bfac8bfcd49','hills','#b8f0c0','#2a8a4a'],
 /* local (embedded) — user's own hero photo, three crops */
 sunset:['LOCAL','sunset','#ffc080','#e0603a','60% 22%','190%'],
 hillcity:['LOCAL','city','#ffd8a8','#c8703a','20% 50%','230%'],
 crew:['LOCAL','friends','#ffb88a','#e0603a','75% 90%','260%']
};
const ART={
 sunset:'<circle cx="270" cy="150" r="46" fill="#fff" opacity=".85"/><path d="M0 190c60-30 110-14 170-4s150-34 230-8v122H0z" fill="#000" opacity=".16"/><path d="M0 230c80-26 140-8 210-2s130-20 190-6v78H0z" fill="#000" opacity=".26"/><g fill="#000" opacity=".3"><rect x="60" y="214" width="14" height="22"/><rect x="80" y="206" width="12" height="30"/><rect x="250" y="220" width="16" height="20"/></g>',
 hills:'<circle cx="310" cy="70" r="30" fill="#fff" opacity=".6"/><path d="M-10 240L100 90l70 100 60-70 190 140z" fill="#fff" opacity=".28"/><path d="M-10 270L70 160l60 70 70-90 120 140z" fill="#000" opacity=".2"/><path d="M60 280c60-30 40-60 100-80" stroke="#fff" stroke-width="5" fill="none" stroke-dasharray="8 10" opacity=".7"/><circle cx="162" cy="198" r="7" fill="#fff"/>',
 forest:'<g fill="#000" opacity=".22"><path d="M40 300l30-130 30 130zM110 300l34-160 34 160zM190 300l28-120 28 120zM260 300l36-170 36 170z"/></g><g fill="#fff" opacity=".22"><path d="M10 300l26-100 26 100zM330 300l24-90 24 90z"/></g><circle cx="330" cy="60" r="26" fill="#fff" opacity=".55"/>',
 desert:'<circle cx="90" cy="90" r="34" fill="#fff" opacity=".7"/><path d="M-10 250c80-70 150-30 220-10s140-40 200-10v80H-10z" fill="#000" opacity=".18"/><path d="M-10 290c90-40 160-10 240 0s120-20 180 0v30H-10z" fill="#000" opacity=".3"/><path d="M230 250v-70c0-30 50-30 50 0v70z" fill="#000" opacity=".25"/>',
 night:'<g fill="#fff"><circle cx="60" cy="50" r="2"/><circle cx="140" cy="90" r="3"/><circle cx="250" cy="40" r="2"/><circle cx="330" cy="100" r="2.5"/><circle cx="200" cy="60" r="1.5"/><circle cx="90" cy="130" r="1.5"/></g><circle cx="300" cy="60" r="22" fill="#fff" opacity=".85"/><path d="M-10 260c90-50 190-20 260-10s110-20 160 0v60H-10z" fill="#000" opacity=".4"/><path d="M120 250l16-34 16 34z" fill="#ffb347"/>',
 ruins:'<g fill="#fff" opacity=".42"><rect x="50" y="110" width="26" height="150"/><rect x="110" y="110" width="26" height="150"/><rect x="170" y="110" width="26" height="150"/><rect x="230" y="110" width="26" height="150"/><rect x="290" y="110" width="26" height="150"/></g><g fill="#fff" opacity=".6"><rect x="40" y="96" width="46" height="14" rx="3"/><rect x="100" y="96" width="46" height="14" rx="3"/><rect x="160" y="96" width="46" height="14" rx="3"/><rect x="220" y="96" width="46" height="14" rx="3"/><rect x="280" y="96" width="46" height="14" rx="3"/></g><rect x="0" y="260" width="400" height="40" fill="#000" opacity=".22"/>',
 city:'<g fill="#000" opacity=".22"><rect x="20" y="150" width="46" height="150"/><rect x="74" y="110" width="40" height="190"/><rect x="122" y="170" width="52" height="130"/><rect x="182" y="90" width="38" height="210"/><rect x="228" y="140" width="56" height="160"/><rect x="292" y="120" width="44" height="180"/><rect x="344" y="180" width="50" height="120"/></g><g fill="#fff" opacity=".5"><rect x="30" y="170" width="8" height="8"/><rect x="48" y="196" width="8" height="8"/><rect x="84" y="140" width="8" height="8"/><rect x="190" y="120" width="8" height="8"/><rect x="238" y="170" width="8" height="8"/><rect x="302" y="150" width="8" height="8"/></g><circle cx="320" cy="60" r="24" fill="#fff" opacity=".6"/>',
 table:'<circle cx="140" cy="150" r="82" fill="#fff" opacity=".55"/><circle cx="140" cy="150" r="58" fill="#000" opacity=".12"/><circle cx="118" cy="140" r="14" fill="#fff" opacity=".6"/><circle cx="160" cy="162" r="18" fill="#fff" opacity=".45"/><circle cx="290" cy="100" r="46" fill="#fff" opacity=".5"/><circle cx="290" cy="100" r="28" fill="#000" opacity=".13"/><circle cx="300" cy="230" r="38" fill="#fff" opacity=".4"/><rect x="236" y="196" width="10" height="80" rx="5" fill="#fff" opacity=".6" transform="rotate(20 241 236)"/>',
 cafe:'<ellipse cx="140" cy="200" rx="70" ry="14" fill="#000" opacity=".15"/><path d="M80 130h120v50a60 60 0 0 1-120 0z" fill="#fff" opacity=".75"/><path d="M200 146h22a18 18 0 0 1 0 36h-26" stroke="#fff" stroke-width="10" fill="none" opacity=".7"/><path d="M110 108c-10-18 10-24 0-42M150 108c-10-18 10-24 0-42M180 108c-10-18 10-24 0-42" stroke="#fff" stroke-width="5" fill="none" opacity=".6" stroke-linecap="round"/><circle cx="310" cy="210" r="46" fill="#fff" opacity=".35"/>',
 bowl:'<g fill="#fff" opacity=".8"><rect x="230" y="70" width="26" height="70" rx="13"/><rect x="270" y="90" width="26" height="70" rx="13"/><rect x="310" y="70" width="26" height="70" rx="13"/><rect x="250" y="120" width="26" height="70" rx="13"/><rect x="290" y="120" width="26" height="70" rx="13"/></g><circle cx="120" cy="190" r="56" fill="#000" opacity=".4"/><g fill="#fff" opacity=".6"><circle cx="106" cy="170" r="6"/><circle cx="126" cy="166" r="6"/><circle cx="116" cy="184" r="6"/></g><path d="M0 260h400" stroke="#fff" stroke-width="6" opacity=".4"/>',
 games:'<rect x="60" y="90" width="96" height="96" rx="20" fill="#fff" opacity=".85" transform="rotate(-12 108 138)"/><g fill="#000" opacity=".5" transform="rotate(-12 108 138)"><circle cx="86" cy="116" r="8"/><circle cx="130" cy="116" r="8"/><circle cx="108" cy="138" r="8"/><circle cx="86" cy="160" r="8"/><circle cx="130" cy="160" r="8"/></g><rect x="210" y="130" width="96" height="96" rx="20" fill="#fff" opacity=".7" transform="rotate(14 258 178)"/><g fill="#000" opacity=".45" transform="rotate(14 258 178)"><circle cx="236" cy="156" r="8"/><circle cx="280" cy="200" r="8"/></g><circle cx="320" cy="60" r="22" fill="#fff" opacity=".5"/>',
 water:'<circle cx="300" cy="70" r="32" fill="#fff" opacity=".7"/><path d="M-10 170c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v160H-10z" fill="#fff" opacity=".3"/><path d="M-10 220c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v100H-10z" fill="#000" opacity=".16"/><ellipse cx="150" cy="190" rx="44" ry="10" fill="#fff" opacity=".5"/>',
 museum:'<rect x="40" y="50" width="120" height="150" fill="#fff" opacity=".7" rx="4"/><rect x="52" y="62" width="96" height="126" fill="#000" opacity=".2"/><circle cx="100" cy="110" r="26" fill="#fff" opacity=".5"/><rect x="200" y="70" width="150" height="100" fill="#fff" opacity=".6" rx="4"/><rect x="212" y="82" width="126" height="76" fill="#000" opacity=".18"/><rect x="0" y="250" width="400" height="50" fill="#000" opacity=".2"/>',
 friends:'<g fill="#fff" opacity=".7"><circle cx="110" cy="120" r="30"/><circle cx="200" cy="100" r="34"/><circle cx="292" cy="124" r="30"/></g><g fill="#000" opacity=".22"><path d="M50 280c0-60 30-86 60-86s60 26 60 86zM140 280c0-66 30-94 60-94s60 28 60 94zM232 280c0-60 30-86 60-86s60 26 60 86z"/></g>',
 market:'<path d="M0 50h400" stroke="#fff" stroke-width="3" opacity=".6"/><g fill="#fff" opacity=".85"><ellipse cx="60" cy="100" rx="22" ry="28"/><ellipse cx="150" cy="120" rx="26" ry="32"/><ellipse cx="250" cy="96" rx="22" ry="28"/><ellipse cx="340" cy="124" rx="24" ry="30"/></g><g stroke="#fff" stroke-width="2" opacity=".6"><path d="M60 50v22M150 50v38M250 50v22M340 50v44"/></g><rect x="0" y="230" width="400" height="70" fill="#000" opacity=".22"/>',
 picnic:'<rect x="40" y="130" width="320" height="140" fill="#fff" opacity=".45" transform="skewX(-12)"/><g fill="#000" opacity=".12" transform="skewX(-12)"><rect x="40" y="130" width="40" height="140"/><rect x="120" y="130" width="40" height="140"/><rect x="200" y="130" width="40" height="140"/><rect x="280" y="130" width="40" height="140"/></g><circle cx="150" cy="190" r="26" fill="#fff" opacity=".8"/><circle cx="240" cy="210" r="20" fill="#fff" opacity=".7"/><circle cx="320" cy="70" r="28" fill="#fff" opacity=".55"/>',
 castle:'<g fill="#000" opacity=".28"><rect x="110" y="110" width="40" height="120"/><rect x="170" y="80" width="50" height="150"/><rect x="240" y="120" width="40" height="110"/><rect x="100" y="100" width="60" height="12"/><rect x="160" y="70" width="70" height="12"/><rect x="230" y="110" width="60" height="12"/></g><g fill="#000" opacity=".22"><path d="M0 300l40-100 40 100zM300 300l36-110 36 110z"/></g><circle cx="50" cy="60" r="26" fill="#fff" opacity=".6"/>'
};
function artSvg(kind){return `<svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">${ART[kind]||ART.hills}</svg>`}
const uns=(id,w)=>`https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=${w}&q=70`;
function photo(k,o={}){
  const p=PH[k]||PH.hike1; const [id,kind,g1,g2,bp,zoom]=p; const cls=o.cls||''; const w=o.w||800;
  const local=id==='LOCAL';
  return `<div class="ph ${cls} ${local?'local':''}" style="--g1:${g1};--g2:${g2};${local?`--local:var(--hero);--bp:${bp};--zoom:${zoom};`:''}${o.style||''}"${o.attr?' '+o.attr:''}>
   ${local?'':`<div class="art">${artSvg(kind)}</div>`}
   ${local?'':`<img src="${uns(id,w)}" alt="${esc(o.alt||'')}" loading="lazy" onload="this.classList.add('ok')" onerror="this.remove()">`}${o.inner||''}</div>`;
}

/* ---------- people ---------- */
const P={
 me:{id:'me',name:'Lina Haddad',c:0},omar:{id:'omar',name:'Omar Khalil',c:1},rana:{id:'rana',name:'Rana Saeed',c:4},
 yousef:{id:'yousef',name:'Yousef Amin',c:2},dana:{id:'dana',name:'Dana Fares',c:3},tarek:{id:'tarek',name:'Tarek Nabil',c:5},
 mariam:{id:'mariam',name:'Mariam Odeh',c:1},sara:{id:'sara',name:'Sara Nimri',c:3},yasmeen:{id:'yasmeen',name:'Yasmeen Tahboub',c:4}
};
const person=id=>P[id]||{id,name:id,c:0};
const av=(m,cls='',extra='')=>`<span class="av c${m.c} ${cls}" title="${esc(m.name)}" ${extra}>${m.id==='me'&&typeof S!=='undefined'&&S.me&&S.me.avatar?`<img src="${esc(S.me.avatar)}" alt="">`:initials(m.name)}</span>`;
const avstack=(list,cls='',max=6)=>`<span class="stack ${cls}">${list.slice(0,max).map((m,i)=>av(m,'', `style="--i:${i}"`)).join('')}${list.length>max?`<span class="av sm c2" style="margin-left:-9px">+${list.length-max}</span>`:''}</span>`;
const mem=(p,o={})=>({id:p.id,name:p.name,c:p.c,prefs:false,voted:false,joined:true,...o});

/* ---------- domain data ---------- */
const TYPES={
 restaurant:{label:'Food & drink',short:'Restaurant / Food',ic:'food',ph:'terrace',blurb:'Dinner, brunch, coffee — anything around a table.',color:'#FF6A4D'},
 activity:{label:'Activity',short:'Activity',ic:'run',ph:'bowl1',blurb:'Sports, games, workshops, outdoors.',color:'#3347FF'},
 tourism:{label:'Tourism / Trip',short:'Tourism / Trip',ic:'bank',ph:'ruins2',blurb:'Day trips, castles, nature, hidden gems.',color:'#3FAE84'},
 other:{label:'Something else',short:'Something else',ic:'spark',ph:'friends2',blurb:'Birthdays, study sessions, family gatherings.',color:'#8E82F0'}
};
const STAGES=[
 {k:'setup',label:'Room created',sub:'Members invited'},
 {k:'prefs',label:'Preferences',sub:'Everyone adds availability + wishes'},
 {k:'recs',label:'Top 3 matches',sub:'Gather finds real places'},
 {k:'vote',label:'Voting',sub:'The group decides'},
 {k:'final',label:'Final plan',sub:'Date, time and place locked'},
 {k:'done',label:'Memories',sub:'Saved to your archive'}
];
const stageIndex=k=>STAGES.findIndex(s=>s.k===k);

const RECS={
 restaurant:[
  {name:'Sufra Terrace',ph:'terrace',match:94,rating:4.6,reviews:1284,area:'Rainbow Street, Amman',cat:'Levantine · Restaurant',dist:'12 min',hours:'Open until 11:30 PM',price:'12–20 JD pp',
   tags:['Outdoor seating','Quiet corners','Vegetarian options','Garden'],
   why:['Everyone is free Friday 7–10 PM','Inside everyone’s budget — mains avg 15 JD','5 of 6 wanted somewhere quiet','Outdoor seating preferred by 4','12 minutes from the selected area'],
   scores:[['Availability',100],['Budget',96],['Atmosphere',88],['Distance',90]],booking:'Reserve on the restaurant’s site'},
  {name:'Kanoon Fireside Grill',ph:'platter',match:88,rating:4.4,reviews:842,area:'Jabal Amman, 2nd Circle',cat:'Grill · Restaurant',dist:'9 min',hours:'Open until 12:00 AM',price:'15–25 JD pp',
   tags:['Indoor','Lively','Groups welcome','Halal'],
   why:['Works for the Friday 7–10 PM overlap','Slightly above two members’ ideal budget','Large tables for groups of 6+','Strong ratings for service'],
   scores:[['Availability',100],['Budget',74],['Atmosphere',70],['Distance',96]],booking:'Call to reserve'},
  {name:'Nour Al Balad Café',ph:'cafe',match:81,rating:4.5,reviews:2109,area:'Downtown Amman',cat:'Café · Small plates',dist:'18 min',hours:'Open until 10:00 PM',price:'8–14 JD pp',
   tags:['Budget friendly','Rooftop','Vegan options'],
   why:['Cheapest of the three — fits every budget','Closes at 10 PM, shortening the evening','Rooftop matches the outdoor preference','Downtown is further for 2 members'],
   scores:[['Availability',82],['Budget',100],['Atmosphere',76],['Distance',60]],booking:'Walk-ins only'}],
 tourism:[
  {name:'Ajloun Castle',ph:'castle',match:92,rating:4.6,reviews:5640,area:'Ajloun',cat:'Historic site · Landmark',dist:'1h 05',hours:'Open 8:00 AM – 5:00 PM',price:'3 JD entry',
   tags:['History','Landmark','Views','Half day'],
   why:['Fits the Saturday 9 AM–4 PM window everyone shared','Entry + transport stays under 20 JD each','History was the top interest for 4 of 5','Viewpoint walk suits the moderate level'],
   scores:[['Availability',100],['Budget',98],['Interests',92],['Distance',70]],booking:'Ticket info on visitjordan.com'},
  {name:'Ajloun Forest Reserve Trail',ph:'hike4',match:87,rating:4.5,reviews:1190,area:'Umm Al Yanabi, Ajloun',cat:'Nature reserve · Hiking',dist:'1h 15',hours:'Open 9:00 AM – 4:00 PM',price:'9 JD entry',
   tags:['Nature','Walking','Hidden gem','Guided'],
   why:['Nature ranked second across the group','Guided trail needs booking a day ahead','Moderate 2-hour walk matches intensity','Inside the Ajloun area everyone picked'],
   scores:[['Availability',92],['Budget',90],['Interests',84],['Distance',66]],booking:'Book a guided trail'},
  {name:'Mar Elias Archaeological Site',ph:'ruins4',match:79,rating:4.3,reviews:410,area:'Listib, Ajloun',cat:'Archaeological site',dist:'1h 10',hours:'Open 9:00 AM – 4:00 PM',price:'Free entry',
   tags:['Hidden gem','History','Quiet','Short visit'],
   why:['Free, so no budget pressure','Only needs about an hour — shorter than planned','Two members asked for hidden gems','Limited facilities on site'],
   scores:[['Availability',90],['Budget',100],['Interests',68],['Distance',68]],booking:''}],
 activity:[
  {name:'Wadi Rummana Trail',ph:'hike1',match:90,rating:4.5,reviews:730,area:'Ajloun Reserve',cat:'Hiking trail',dist:'55 min',hours:'Open 9:00 AM – 4:00 PM',price:'9 JD entry',
   tags:['Outdoor','Moderate','Nature'],why:['Outdoor — which everyone chose','Moderate intensity matches the group','Within the 15 JD cap'],
   scores:[['Availability',96],['Budget',92],['Vibe',90],['Distance',70]],booking:''},
  {name:'Strike Bowling Lounge',ph:'bowl1',match:84,rating:4.4,reviews:520,area:'Abdoun, Amman',cat:'Bowling · Arcade',dist:'14 min',hours:'Open until 1:00 AM',price:'7 JD pp',
   tags:['Indoor','Lively','Beginner friendly'],why:['Open late enough for the window','Two members preferred indoor','Lanes for 4, no booking drama'],
   scores:[['Availability',100],['Budget',96],['Vibe',78],['Distance',92]],booking:'Book a lane'},
  {name:'Dice & Co. Board-Game Café',ph:'games2',match:76,rating:4.6,reviews:298,area:'Jabal Weibdeh, Amman',cat:'Board-game café',dist:'11 min',hours:'Open until 11:00 PM',price:'5 JD pp',
   tags:['Indoor','Chill','500+ games'],why:['Cheapest option per person','Tables for 4–6 people','Calm — but not very active'],
   scores:[['Availability',100],['Budget',100],['Vibe',52],['Distance',94]],booking:'Walk-ins welcome'}],
 ummqais:[
  {name:'Umm Qais Archaeological Site',ph:'sunset',match:93,rating:4.7,reviews:3120,area:'Umm Qais, Irbid',cat:'Archaeological site · Viewpoint',dist:'1h 40',hours:'Open 8:00 AM – 6:00 PM',price:'3 JD entry',
   tags:['Sunset','History','Views','Landmark'],
   why:['The 4:30 PM start works for all four of you','Entry is 3 JD — under everyone’s limit','Sunset over the valley was the whole reason','History ranked first for three members'],
   scores:[['Availability',100],['Budget',98],['Interests',94],['Distance',62]],booking:'Ticket info on visitjordan.com'},
  {name:'Umm Qais Terrace Restaurant',ph:'terrace',match:85,rating:4.3,reviews:640,area:'Umm Qais, Irbid',cat:'Restaurant · Levantine',dist:'1h 40',hours:'Open until 9:00 PM',price:'10–18 JD pp',
   tags:['Views','Outdoor','Dinner'],why:['Same viewpoint, with dinner included','Sits above two members’ budgets','Outdoor terrace — everyone preferred'],
   scores:[['Availability',90],['Budget',70],['Interests',80],['Distance',62]],booking:'Call to reserve'},
  {name:'Al Himma Hot Springs',ph:'deadsea',match:74,rating:4.0,reviews:880,area:'Mukheiba, Irbid',cat:'Hot springs',dist:'2h 20',hours:'Open until 8:00 PM',price:'5 JD entry',
   tags:['Relaxation','Water','Family friendly'],why:['Cheapest of the three','40 min further from the meeting point','Misses the sunset the group asked for'],
   scores:[['Availability',80],['Budget',100],['Interests',60],['Distance',40]],booking:''}]
};
const roomRecs=r=>RECS[r.recsKey]||RECS[r.type]||RECS.activity;

let ROOMS=[
 {id:'r1',name:'Friday Dinner Club',type:'restaurant',city:'Amman',area:'Jabal Amman / Rainbow St',note:'Somewhere we can actually hear each other.',stage:'prefs',created:'Oct 2',
  window:'Fri 9 Oct, 7–10 PM',date:'Fri 9 Oct',time:'8:00 PM',
  members:[mem(P.me,{host:true}),mem(P.omar,{prefs:true}),mem(P.rana,{prefs:true}),mem(P.yousef,{prefs:true}),mem(P.dana,{prefs:true}),mem(P.tarek,{prefs:true})],votes:{},winner:null,
  meet:{on:true,date:'Wed 7 Oct',time:'9:30 PM',link:'meet.gather.app/fdc-7q2'}},
 {id:'r2',name:'Ajloun Day Trip',type:'tourism',city:'Ajloun',area:'Ajloun governorate',note:'One full Saturday, castle + something green.',stage:'vote',created:'Sep 28',
  window:'Sat 10 Oct, 9 AM – 4 PM',date:'Sat 10 Oct',time:'9:00 AM',
  members:[mem(P.mariam,{host:true,prefs:true}),mem(P.me,{prefs:true}),mem(P.sara,{prefs:true}),mem(P.yasmeen,{prefs:true}),mem(P.rana,{prefs:true})],votes:{mariam:0,sara:0,yasmeen:1},winner:null,
  meet:{on:true,date:'Thu 8 Oct',time:'8:00 PM',link:'meet.gather.app/ajl-4x9'}},
 {id:'r3',name:'Saturday Something Active',type:'activity',city:'Amman',area:'Anywhere in Amman',note:'We keep saying we’ll move more.',stage:'recs',created:'Sep 30',
  window:'Sat 10 Oct, 4–8 PM',date:'Sat 10 Oct',time:'4:00 PM',
  members:[mem(P.me,{host:true,prefs:true}),mem(P.omar,{prefs:true}),mem(P.dana,{prefs:true}),mem(P.tarek,{prefs:true})],votes:{},winner:null,meet:{on:false}},
 {id:'r4',name:'Umm Qais Sunset',type:'tourism',city:'Irbid',area:'Umm Qais',note:'',stage:'final',created:'Sep 22',recsKey:'ummqais',
  window:'Thu 15 Oct, 4:30 PM',date:'Thu 15 Oct',time:'4:30 PM',
  members:[mem(P.me,{prefs:true}),mem(P.yousef,{host:true,prefs:true}),mem(P.sara,{prefs:true}),mem(P.dana,{prefs:true})],votes:{me:0,yousef:0,sara:0,dana:1},winner:0,
  meet:{on:true,date:'Tue 13 Oct',time:'9:00 PM',link:'meet.gather.app/uq-sun'}}
];
const room=id=>ROOMS.find(r=>r.id===id)||ROOMS[0];

let ARCHIVE=[
 {id:'a1',name:'Strike Night',type:'activity',place:'Strike Bowling Lounge',location:'Abdoun, Amman',date:'19 Sep 2026',mon:'Sep 2026',ph:'bowl1',members:['omar','dana','tarek','me'],note:'Tarek bowled a 41 and still claimed victory.',
  photos:[
   {id:'p1',k:'bowl1',cap:'Opening frame',people:['Omar Khalil','Tarek Nabil'],loc:'Abdoun',lay:'t'},
   {id:'p2',k:'bowl2',cap:'Gutter ball era',people:['Dana Fares'],loc:'Abdoun',lay:'ls'},
   {id:'p3',k:'friends3',cap:'Winners (self-declared)',people:['Tarek Nabil','Lina Haddad'],loc:'Abdoun',lay:'p'},
   {id:'p4',k:'bowl3',cap:'Round two',people:['Omar Khalil'],loc:'Abdoun',lay:'t'}]},
 {id:'a2',name:'Girls’ Day in Ajloun',type:'tourism',place:'Ajloun Castle',location:'Ajloun',date:'23 Aug 2026',mon:'Aug 2026',ph:'castle',members:['mariam','sara','yasmeen','me'],note:'We climbed every single tower.',
  photos:[
   {id:'p5',k:'castle',cap:'The top tower, worth every step',people:['Mariam Odeh','Sara Nimri'],loc:'Ajloun Castle',lay:'ls'},
   {id:'p6',k:'hike4',cap:'Forest shortcut (not a shortcut)',people:['Yasmeen Tahboub'],loc:'Ajloun',lay:'p'},
   {id:'p7',k:'picnic',cap:'Lunch in the shade',people:['Sara Nimri','Yasmeen Tahboub'],loc:'Ajloun',lay:'t'},
   {id:'p8',k:'friends2',cap:'Group photo at the gate',people:['Mariam Odeh','Sara Nimri','Yasmeen Tahboub'],loc:'Ajloun Castle',lay:'t'},
   {id:'p9',k:'valley',cap:'Green, so green',people:[],loc:'Ajloun',lay:'ls'}]},
 {id:'a3',name:'Rainbow Street Food Crawl',type:'restaurant',place:'Rainbow Street',location:'Downtown Amman',date:'11 Jul 2026',mon:'Jul 2026',ph:'mezze',members:['omar','rana','yousef','me'],note:'Four stops, one very full group.',
  photos:[
   {id:'p10',k:'mezze',cap:'Stop one: all the dips',people:['Omar Khalil'],loc:'Rainbow Street',lay:'t'},
   {id:'p11',k:'falafel',cap:'Stop two: the good falafel',people:['Rana Saeed','Yousef Amin'],loc:'Rainbow Street',lay:'ls'},
   {id:'p12',k:'lanterns',cap:'Golden hour on the steps',people:['Rana Saeed'],loc:'Rainbow Street',lay:'p'},
   {id:'p13',k:'coffee2',cap:'Closing coffee',people:['Lina Haddad','Omar Khalil'],loc:'Downtown',lay:'t'}]},
 {id:'a4',name:'Wadi Rum Weekend',type:'tourism',place:'Wadi Rum Protected Area',location:'Wadi Rum',date:'18 Apr 2026',mon:'Apr 2026',ph:'desert1',members:['mariam','dana','yousef','me'],note:'Slept under more stars than we could count.',
  photos:[
   {id:'p14',k:'desert1',cap:'Red sand, no signal',people:['Dana Fares'],loc:'Wadi Rum',lay:'ls'},
   {id:'p15',k:'desertnight',cap:'3 AM sky',people:[],loc:'Wadi Rum',lay:'p'},
   {id:'p16',k:'desert2',cap:'Camp, home for a night',people:['Mariam Odeh','Yousef Amin'],loc:'Wadi Rum',lay:'t'},
   {id:'p17',k:'hike2',cap:'Climb to the sunset rock',people:['Lina Haddad'],loc:'Wadi Rum',lay:'t'}]},
 {id:'a5',name:'Jerash Morning',type:'tourism',place:'Jerash Archaeological Site',location:'Jerash',date:'2 May 2026',mon:'May 2026',ph:'ruins2',members:['mariam','dana','me'],note:'Early start, empty columns, no regrets.',
  photos:[
   {id:'p18',k:'ruins2',cap:'The oval plaza before the crowds',people:['Mariam Odeh'],loc:'Jerash',lay:'ls'},
   {id:'p19',k:'ruins3',cap:'Columns for days',people:['Dana Fares'],loc:'Jerash',lay:'p'},
   {id:'p20',k:'ruins1',cap:'The theatre',people:[],loc:'Jerash',lay:'t'}]}
];
ARCHIVE.sort((a,b)=>new Date(b.date)-new Date(a.date));
const arch=id=>ARCHIVE.find(a=>a.id===id)||ARCHIVE[0];

const PLACES=[
 {n:'Sufra Terrace',c:'Restaurant',a:'Rainbow St',ph:'terrace',pr:'12–20 JD',st:'Live',v:1284},
 {n:'Ajloun Castle',c:'Landmark',a:'Ajloun',ph:'castle',pr:'3 JD',st:'Live',v:5640},
 {n:'Strike Bowling Lounge',c:'Activity',a:'Abdoun',ph:'bowl1',pr:'7 JD',st:'Live',v:520},
 {n:'Wadi Rummana Trail',c:'Hiking',a:'Ajloun Reserve',ph:'hike1',pr:'9 JD',st:'Live',v:730},
 {n:'Nour Al Balad Café',c:'Café',a:'Downtown',ph:'cafe',pr:'8–14 JD',st:'Live',v:2109},
 {n:'Dice & Co. Board-Game Café',c:'Activity',a:'Jabal Weibdeh',ph:'games2',pr:'5 JD',st:'Review',v:298},
 {n:'Jerash Archaeological Site',c:'Landmark',a:'Jerash',ph:'ruins2',pr:'10 JD',st:'Live',v:4020},
 {n:'Darat al Funun',c:'Culture',a:'Jabal Amman',ph:'museum2',pr:'Free',st:'Live',v:612},
 {n:'Hashem Restaurant',c:'Restaurant',a:'Downtown',ph:'falafel',pr:'3–6 JD',st:'Review',v:3380},
 {n:'Dead Sea Panorama',c:'Nature',a:'Dead Sea',ph:'deadsea',pr:'15 JD',st:'Hidden',v:940}
];

/* ---------- state ---------- */
const S={me:{name:'Lina Haddad',user:'lina.haddad',email:'lina@example.com',bio:'Amman-based, always the one making the group chat decide. Collects castles, late dinners and sunsets.',city:'Amman'},
  tries:{left:1,total:2},prefDraft:null,create:{step:1,name:'',type:'restaurant',cover:'cob',city:'Amman',area:'Rainbow Street, Jabal Amman',from:'Fri 9',to:'Sun 11'},
  inv:{sent:{omar:true}},filters:{},voteDemo:{},combineDone:false,savedPlaces:['terrace','castle','falafel','deadsea']};

/* ================= GATHER — engine (router, shells, motion) ================= */
const V={}, INIT={}, ACT={}; let CLEAN=[]; let CUR={name:'home',args:[]}; let PREV=null; let firstRender=true;
const onClean=fn=>CLEAN.push(fn);

/* ---------- routing ---------- */
const PUB=['home','town','pricing'], AUTH=['login','register','verify','forgot','reset'];
const APPV=['dashboard','rooms','create','invite','room','recs','vote','final','archive','gallery','profile','subscription'];
function parse(){
  const h=location.hash.replace(/^#\/?/,'').split('?')[0]; const parts=h.split('/').filter(Boolean);
  const name=parts[0]||'home'; return {name,args:parts.slice(1)};
}
function shellOf(n){ if(n==='home')return 'pub'; if(PUB.includes(n))return 'pub'; if(AUTH.includes(n)||n==='404')return 'none'; if(n==='prefs'||n==='combine')return 'none'; if(n==='admin')return 'admin'; return 'app'; }
function go(path){ location.hash='#/'+path.replace(/^#?\/?/,''); }
window.addEventListener('hashchange',()=>navigate());
function navigate(opts={}){
  const next=parse(); const same=PREV&&PREV.name===next.name;
  const quick = opts.quick || (same && (next.name==='prefs'||next.name==='admin'||next.name==='create'));
  if(firstRender){ firstRender=false; render(); return; }
  if(quick){ render({anim:true,from:PREV}); return; }
  const w=$('#wipe'); w.className='wipe go';
  setTimeout(()=>{ render(); window.scrollTo(0,0); w.className='wipe out'; setTimeout(()=>{w.className='wipe reset';void w.offsetWidth;w.className='wipe'},520)},440);
}
function render(o={}){
  CLEAN.forEach(f=>{try{f()}catch(e){}}); CLEAN=[];
  const r=parse(); const prev=PREV; PREV=CUR; CUR=r;
  const root=app(); const sy=o.keepScroll?window.scrollY:0;
  const fn=V[r.name]||V['404']; const shell=shellOf(V[r.name]?r.name:'404');
  let html='';
  try{ html=fn(...r.args); }catch(e){ console.error(e); html=`<div class="page wrap"><h2>Something broke</h2><pre>${esc(e.stack)}</pre></div>`; }
  document.title='Gather — '+(r.name==='home'?'Plan together, decide together':r.name);
  root.className=o.noanim?'noanim':'';
  root.innerHTML=(shell==='pub'?navPub(r.name):shell==='app'?navApp(r.name):'')+html+(shell==='pub'&&r.name!=='home'?footer():'');
  if(o.keepScroll) window.scrollTo(0,sy);
  hydrate(); try{ INIT[r.name]&&INIT[r.name](...r.args); }catch(e){console.error(e)}
  drawerRefresh();
}
const rerender=()=>render({keepScroll:true,noanim:true});

/* ---------- nav shells ---------- */
const brand=(go='')=>`<a class="brand" href="#/${go}"><span class="mark"><i></i><i></i><i></i></span>Gather</a>`;
function navPub(cur){
  const L=(h,l,k)=>`<a href="#/${h}" class="${cur===k?'on':''}">${l}</a>`;
  return `<div class="nav"><div class="bar">${brand()}
   <div class="nav-links"><a href="#/" data-scroll="how">How it works</a><a href="#/" data-scroll="features">Features</a><a href="#/" data-scroll="discover">Discover</a>${L('town','New to town','town')}${L('pricing','Pricing','pricing')}</div>
   <span style="width:12px"></span><a href="#/login" class="lnk">Log in</a><a class="btn s" href="#/register">Start a Gather</a></div></div>`;
}
function navApp(cur){
  const map={dashboard:'dashboard',rooms:'rooms',room:'rooms',create:'rooms',invite:'rooms',recs:'rooms',vote:'rooms',final:'rooms',archive:'archive',gallery:'archive',profile:'profile',subscription:'profile'};
  const c=map[cur]; const L=(k,l)=>`<a href="#/${k}" class="${c===k?'on':''}">${l}</a>`;
  return `<div class="nav"><div class="bar">${brand('dashboard')}
   <div class="nav-links">${L('dashboard','Dashboard')}${L('rooms','Rooms')}${L('archive','Archive')}${L('profile','Profile')}</div>
   <span style="width:8px"></span>
   <button class="bell" data-act="notif" aria-label="Notifications">${icon('bell')}<s></s></button>
   <a class="btn s" href="#/create">${icon('plus')}New Gather</a>
   <a href="#/profile" style="padding:0">${av(P.me,'')}</a></div></div>`;
}
function footer(){
  return `<footer class="big"><div class="wrap"><div class="row sp w g24"><div><div class="brand" style="font-size:30px">${'<span class="mark"><i></i><i></i><i></i></span>'}Gather</div><p style="max-width:32ch;opacity:.7;margin-top:12px">Good places are better together. Made for people who’d rather show up than scroll.</p></div>
   <div class="row g24 w"><a href="#/">Home</a><a href="#/town">New to town</a><a href="#/pricing">Pricing</a><a href="#/login">Log in</a><a href="#/admin">Admin</a></div></div>
   <div class="wm">gather</div><p class="xs" style="opacity:.5;margin-top:20px">© 2026 Gather · a graduation project · Amman, Jordan</p></div></footer>`;
}

/* ---------- events ---------- */
document.addEventListener('click',e=>{
  const t=e.target;
  const sc=t.closest('[data-scroll]'); if(sc){ e.preventDefault(); const id=sc.dataset.scroll; const doIt=()=>{const el=document.getElementById(id); el&&window.scrollTo({top:el.getBoundingClientRect().top+scrollY-70,behavior:'smooth'})}; if(CUR.name!=='home'){location.hash='#/';setTimeout(doIt,900)}else doIt(); return; }
  const g=t.closest('[data-go]'); if(g){ e.preventDefault(); go(g.dataset.go); return; }
  const a=t.closest('[data-act]'); if(a){ const f=ACT[a.dataset.act]; if(f){ f(a,e); } return; }
  if(t.classList&&t.classList.contains('scrim')) closeModal();
  if(!t.closest('.drawer')) { const p=$('.dock-panel'); p&&p.remove(); }
});
document.addEventListener('keydown',e=>{ if(e.key==='Escape'){ closeModal(); const p=$('.dock-panel'); p&&p.remove(); } });

/* ---------- toast / modal / confetti ---------- */
function toast(msg,ic='check'){ $$('.toast').forEach(x=>x.remove()); const d=document.createElement('div'); d.className='toast'; d.innerHTML=icon(ic)+esc(msg); document.body.appendChild(d); setTimeout(()=>d.remove(),2600); }
function modal(html){ closeModal(); const d=document.createElement('div'); d.className='scrim'; d.innerHTML=`<div class="modal" role="dialog">${html}</div>`; document.body.appendChild(d); return d; }
function closeModal(){ $$('.scrim').forEach(x=>x.remove()); }
ACT.close=()=>closeModal();
ACT.soon=(el)=>toast(el.dataset.msg||'Prototype — this opens an external page','ext');
function confetti(n=110){
  const cols=['#3347FF','#8CE7C0','#FFE17A','#C9C2FF','#FF6A4D','#fff'];
  for(let i=0;i<n;i++){ const c=document.createElement('i'); c.className='cf'; c.style.left=Math.random()*100+'vw'; c.style.background=cols[i%cols.length];
    c.style.setProperty('--x',(Math.random()*200-100)+'px'); c.style.animationDuration=(2+Math.random()*2)+'s'; c.style.animationDelay=Math.random()*.6+'s'; c.style.width=(6+Math.random()*8)+'px'; c.style.height=(8+Math.random()*12)+'px'; document.body.appendChild(c); setTimeout(()=>c.remove(),5200); }
}

/* ---------- hydrate: reveals, counters, bars, parallax ---------- */
let IO=null;
function countUp(el){
  const to=parseFloat(el.dataset.count), dur=+el.dataset.dur||1500, suf=el.dataset.suffix||'', dec=+el.dataset.dec||0; const t0=performance.now();
  const ease=t=>1-Math.pow(1-t,3);
  (function f(now){ const p=clamp((now-t0)/dur,0,1); el.textContent=(to*ease(p)).toFixed(dec)+suf; if(p<1)requestAnimationFrame(f); })(t0);
}
function reveal(el){
  if(el.classList.contains('rv')) el.classList.add('vis');
  if(el.classList.contains('draw')) el.classList.add('vis');
  if(el.dataset.count!==undefined && !el._counted){ el._counted=1; setTimeout(()=>countUp(el),+el.dataset.delay||0); }
  if(el.dataset.w!==undefined){ setTimeout(()=>{el.style.width=el.dataset.w+'%'},+el.dataset.delay||80); }
  if(el.dataset.h!==undefined){ setTimeout(()=>{el.style.height=el.dataset.h+'%'},+el.dataset.delay||80); }
  if(el.dataset.p!==undefined){ el.style.setProperty('--p',el.dataset.p); }
}
function hydrate(){
  if(IO) IO.disconnect();
  IO=new IntersectionObserver(es=>es.forEach(en=>{ if(en.isIntersecting){ reveal(en.target); IO.unobserve(en.target);} }),{threshold:.12,rootMargin:'0px 0px -6% 0px'});
  $$('.rv,.draw,[data-count],[data-w],[data-h],[data-p]').forEach(el=>IO.observe(el));
  $$('[data-d]').forEach(e=>{ e.style.setProperty('--d',e.dataset.d); e.style.setProperty('--s',(Math.abs(+e.dataset.d)/40).toFixed(2)*(e.dataset.d<0?-1:1)); });
  /* parallax containers */
  $$('.pxc').forEach(c=>{
    const mm=e=>{ const r=c.getBoundingClientRect(); c.style.setProperty('--mx',((e.clientX-r.left)/r.width-.5)*2); c.style.setProperty('--my',((e.clientY-r.top)/r.height-.5)*2); };
    c.addEventListener('mousemove',mm);
  });
  const sc=()=>{ $$('.pxc').forEach(c=>{ const r=c.getBoundingClientRect(); if(r.bottom<-200||r.top>innerHeight+200)return; c.style.setProperty('--sy',(-r.top/10).toFixed(1)); }); };
  window.addEventListener('scroll',sc,{passive:true}); onClean(()=>window.removeEventListener('scroll',sc)); sc();
}

/* ---------- screen index drawer ---------- */
const SCREENS=[
 ['Public',[['Homepage','','home'],['How Gather works','#how','home'],['Features','#features','home'],['New to Town','town','town'],['Subscription / 2 free tries','pricing','pricing'],['404','404','404']]],
 ['Account',[['Login','login','login'],['Register','register','register'],['Verify email','verify','verify'],['Forgot password','forgot','forgot'],['Reset password','reset','reset']]],
 ['Plan together',[['Dashboard','dashboard','dashboard'],['Rooms','rooms','rooms'],['Create Gather','create/1','create'],['Invite friends','invite/r1','invite'],['Gather Room (+ Meet Online)','room/r1','room'],
   ['Prefs 1 · Availability','prefs/r1/1','prefs'],['Prefs 2 · Budget','prefs/r1/2','prefs'],['Prefs 3 · Interests','prefs/r1/3','prefs'],['Prefs 4 · Location','prefs/r1/4','prefs'],['Prefs 5 · Details / AI','prefs/r1/5','prefs'],['Prefs 6 · Review','prefs/r1/6','prefs'],
   ['Combining preferences','combine/r1','combine'],['Recommendations','recs/r1','recs'],['Voting','vote/r2','vote'],['Final plan','final/r4','final']]],
 ['After the plan',[['Archive timeline','archive','archive'],['Shared gallery','gallery/a2','gallery'],['Profile','profile','profile'],['Subscription','subscription','subscription']]],
 ['Admin',[['Dashboard','admin','admin'],['Users','admin/users','admin'],['Rooms','admin/rooms','admin'],['Places','admin/places','admin'],['Reports','admin/reports','admin'],['Statistics','admin/stats','admin'],['Settings','admin/settings','admin']]]
];
function drawerRefresh(){
  let d=$('.drawer'); if(!d){ d=document.createElement('div'); d.className='drawer'; document.body.appendChild(d); }
  d.innerHTML=`<button class="dock-btn" data-act="dock">${icon('grid')}All screens</button>`;
}
ACT.dock=(el,e)=>{ e.stopPropagation(); const d=$('.drawer'); let p=$('.dock-panel'); if(p){p.remove();return;} p=document.createElement('div'); p.className='dock-panel';
  const cur=location.hash.replace(/^#\/?/,'');
  p.innerHTML=`<div class="row sp"><b class="d" style="font-size:1.3rem">Every screen</b><span class="xs mut">tap to jump</span></div>`+SCREENS.map(([g,items])=>`<h5>${g}</h5>`+items.map(([l,h,k])=>`<a href="${h.startsWith('#')?'#/':'#/'+h}" ${h.startsWith('#')?`data-scroll="${h.slice(1)}"`:''} class="${cur===h?'cur':''}"><b>${icon('check')}</b>${l}</a>`).join('')).join('');
  d.appendChild(p); };

/* ---------- small shared view helpers ---------- */
const sticker=(txt,cls='',style='')=>`<span class="sticker ${cls}" style="${style}">${txt}</span>`;
function mapSvg(o={}){
  const w=o.w||600,h=o.h||400; const pins=o.pins||[]; const rad=o.radius; const center=o.center||[w*.5,h*.5];
  return `<svg viewBox="0 0 ${w} ${h}" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
   <rect width="${w}" height="${h}" fill="#E9EFFA"/>
   <path d="M-20 ${h*.78}C${w*.2} ${h*.62} ${w*.35} ${h*.9} ${w*.6} ${h*.8}S${w*.9} ${h*.6} ${w+20} ${h*.7}V${h+20}H-20z" fill="#CFE0F7"/>
   <g fill="#CDEEDD"><rect x="${w*.08}" y="${h*.12}" width="${w*.18}" height="${h*.2}" rx="26"/><rect x="${w*.72}" y="${h*.5}" width="${w*.2}" height="${h*.16}" rx="26"/><circle cx="${w*.45}" cy="${h*.2}" r="${h*.08}"/></g>
   <g stroke="#fff" stroke-width="16" stroke-linecap="round" fill="none"><path d="M0 ${h*.35}H${w}"/><path d="M0 ${h*.62}C${w*.3} ${h*.55} ${w*.6} ${h*.7} ${w} ${h*.58}"/><path d="M${w*.3} 0V${h}"/><path d="M${w*.68} 0C${w*.7} ${h*.4} ${w*.62} ${h*.6} ${w*.66} ${h}"/></g>
   <g stroke="#FFE9A0" stroke-width="9" stroke-linecap="round" fill="none"><path d="M${w*.12} ${h*.05}C${w*.3} ${h*.3} ${w*.6} ${h*.4} ${w*.9} ${h*.3}"/></g>
   <g stroke="#fff" stroke-width="5" fill="none"><path d="M${w*.5} 0V${h}"/><path d="M0 ${h*.2}H${w}"/><path d="M0 ${h*.5}H${w}"/><path d="M${w*.15} 0V${h}"/><path d="M${w*.85} 0V${h}"/></g>
   ${(o.labels||[]).map(l=>`<text x="${l[1]}" y="${l[2]}" font-family="Instrument Sans,sans-serif" font-weight="700" font-size="${l[3]||13}" letter-spacing="1.5" fill="#6a7596" opacity=".8">${l[0]}</text>`).join('')}
   ${rad?`<circle class="mapr" cx="${center[0]}" cy="${center[1]}" r="${rad}" fill="#3347FF" fill-opacity=".14" stroke="#3347FF" stroke-width="3" stroke-dasharray="9 8" style="transition:r .5s var(--ease)"/>`:''}
   ${o.route?`<path class="rt" d="${o.route}" fill="none" stroke="#3347FF" stroke-width="6" stroke-linecap="round" stroke-dasharray="1 14" style="--len:900"/>`:''}
   ${pins.map((p,i)=>`<g class="marker" style="animation-delay:${.3+i*.18}s;transform-origin:${p[0]}px ${p[1]}px"><circle cx="${p[0]}" cy="${p[1]+2}" r="${p[3]||17}" fill="#0e1630" opacity=".15"/><path d="M${p[0]} ${p[1]}c-14-16-22-26-22-38a22 22 0 0 1 44 0c0 12-8 22-22 38z" transform="translate(0 0)" fill="${p[2]||'#FF6A4D'}" stroke="#fff" stroke-width="3"/><circle cx="${p[0]}" cy="${p[1]-38}" r="8" fill="#fff"/>${p[4]?`<text x="${p[0]}" y="${p[1]-34}" text-anchor="middle" font-family="Bricolage Grotesque" font-weight="800" font-size="12" fill="#0e1630">${p[4]}</text>`:''}</g>`).join('')}
  </svg>`;
}
const matchBadge=(n,cls='')=>`<div class="score ${cls}"><div><b data-count="${n}" data-suffix="%">0%</b><small>GROUP MATCH</small></div></div>`;
const prog=(p,cls='')=>`<div class="prog ${cls}"><i data-w="${p}"></i></div>`;
function statusOf(r){
  const joined=r.members.filter(m=>m.joined).length,total=r.members.length, np=r.members.filter(m=>m.prefs).length, nv=Object.keys(r.votes).length, me=r.members.find(m=>m.id==='me');
  if(r.stage==='setup')return{text:`${joined} of ${total} joined`,cta:'Invite members',to:`invite/${r.id}`,cls:'a'};
  if(r.stage==='prefs'){ if(me&&!me.prefs) return{text:`Waiting for your preferences · ${np}/${total}`,cta:'Add preferences',to:`prefs/${r.id}/1`,cls:'a'}; return{text:`${np}/${total} submitted`,cta:np===total?'Find the top 3':'Open room',to:np===total?`combine/${r.id}`:`room/${r.id}`,cls:'a'}; }
  if(r.stage==='recs')return{text:'Recommendations ready',cta:'See top 3',to:`recs/${r.id}`,cls:'c'};
  if(r.stage==='vote'){ if(!('me' in r.votes)) return{text:`Your vote is needed · ${nv}/${total} voted`,cta:'Vote now',to:`vote/${r.id}`,cls:'b'}; return{text:`${nv}/${total} voted`,cta:'See voting',to:`vote/${r.id}`,cls:'b'}; }
  if(r.stage==='final')return{text:'Final plan ready',cta:'View plan',to:`final/${r.id}`,cls:'c'};
  return{text:'Completed',cta:'View memories',to:'archive',cls:'c'};
}

/* ================= PUBLIC VIEWS ================= */
const FORM={};
document.addEventListener('submit',e=>{const f=e.target.closest('[data-form]'); if(f){e.preventDefault(); FORM[f.dataset.form]&&FORM[f.dataset.form](f);}});

const polaroid=(k,cap,o={})=>`<div class="polaroid ${o.cls||''}" style="${o.style||''}">${photo(k,{w:o.w||500,cls:o.pc||''})}<span class="cp">${esc(cap)}</span></div>`;

/* ---------- HOME ---------- */
function homeHow(){
 const S6=[['Create','Name it, pick what you’re planning.','spark','friends2'],['Invite','Share a link — friends join in a tap.','users','friends3'],['Add preferences','Dates, budget, taste. One calm step at a time.','cal','mezze'],['Match','Gather combines every constraint.','compass','skyline'],['Vote','Top 3 places. One vote each, results sealed.','vote','games1'],['Go','Plan locked. Date, place, map, done.','pin','sunset']];
 return `<section class="how" id="how"><div class="wide">
  <div class="cap rv" style="color:var(--cob)">How Gather works</div>
  <h2 class="rv" style="--i:1;margin-top:14px">From “we should go somewhere” to <span style="color:var(--cob)">“see you at 8”.</span></h2>
  <div class="route"><svg class="path draw" viewBox="0 0 1000 300" preserveAspectRatio="none"><path class="rt" d="M0 150C90 40 170 40 250 130S400 230 500 140 650 50 750 140 910 230 1000 120" fill="none" stroke="#3347FF" stroke-width="5" stroke-dasharray="2 14" stroke-linecap="round" style="--len:1400;stroke-dasharray:2 14;stroke-dashoffset:0;opacity:.0" /><path class="rt" d="M0 150C90 40 170 40 250 130S400 230 500 140 650 50 750 140 910 230 1000 120" fill="none" stroke="#3347FF" stroke-width="5" stroke-linecap="round" style="--len:1400"/></svg>
  <div class="steps">${S6.map((s,i)=>`<div class="step rv ${i%2?'z':'rot'}" style="--i:${i};--r:${[-3,2,-2,3,-3,2][i]}deg;--rr:${[-10,8,-8,10,-10,8][i]}deg;--rf:${[-2,1.5,-1.5,2,-2,1.5][i]}deg"><span class="n">0${i+1}</span>${photo(s[3],{w:360})}<div class="row g8" style="margin-bottom:6px;color:var(--cob)">${icon(s[2])}</div><h4>${s[0]}</h4><p>${s[1]}</p></div>`).join('')}</div></div>
 </div></section>`;
}

const FEAT=[
 ['Smart matches','Real places, ranked for your whole group','Gather checks everyone’s dates, budgets and taste against real places, then shows the three that fit best — and exactly why.'],
 ['Group calendar','Find the hour you’re all free','Everyone taps their free days and sets hours. Gather lines them up and highlights the overlap.'],
 ['Group voting','One vote each. Sealed until the end.','Nobody follows the crowd: results stay hidden until the last vote lands. Ties trigger a quick revote.'],
 ['Shared gallery','Keep the day, together','Everyone adds photos to one scrapbook — captions, people, places. Memories from the day, not a hard drive.'],
 ['Meet online','Can’t meet? Plan on a call','Every room has a built-in meeting link with date, time and a one-tap join. No separate app juggling.'],
 ['Final plan','“We actually decided.”','One page: where, when, who’s coming, how to get there. Mark it done and it lands in your archive.']
];
function featDemo(i){
 const r3=[['Sufra Terrace','terrace',94],['Kanoon Grill','platter',88],['Nour Café','cafe',81]];
 if(i===0) return `<div class="demo" style="background:var(--lil-l)"><div style="position:relative;height:340px">${r3.map((r,j)=>`<div class="pcard" style="position:absolute;left:${j*34}px;top:${j*92}px;width:${300+j*10}px;rotate:${[-3,2,-1][j]}deg;animation:demoin .6s ${j*.15}s var(--ease) backwards"><div class="ph" style="position:relative">${photo(r[1],{w:200,style:'position:absolute;inset:0;border-radius:0'})}</div><div style="flex:1"><b>${r[0]}</b><small>Everyone free · inside budget</small></div><span class="chip but" style="font-weight:800" data-count="${r[2]}" data-suffix="%">0%</span></div>`).join('')}<div class="sticker" style="position:absolute;right:0;bottom:6px;background:var(--coral);color:#fff">top 3 ✦</div></div></div>`;
 if(i===1){ const rows=[['Dana',[1,1,0,1]],['Omar',[0,1,1,1]],['Lina',[0,1,0,1]],['You',[1,1,1,1]]]; return `<div class="demo" style="background:var(--mint-l)"><div class="heat"><span></span>${['Thu','Fri','Sat','Sun'].map(d=>`<b class="center">${d}</b>`).join('')}${rows.map(r=>`<b>${r[0]}</b>${r[1].map((v,j)=>`<i class="${v?'y':''} ${v&&j===1?'all':''}" style="animation:demoin .5s ${(j+1)*.1}s backwards">${v?'18–22':'—'}</i>`).join('')}`).join('')}</div><div class="row g8 mt24"><span class="chip mint">${icon('check')}Everyone is free Fri 18:00–22:00</span></div></div>`; }
 if(i===2) return `<div class="demo" style="background:var(--but-l)">${[['Sufra Terrace',58,'terrace'],['Kanoon Grill',28,'platter'],['Nour Café',14,'cafe']].map((o,j)=>`<div class="row g16" style="margin-bottom:18px;animation:demoin .5s ${j*.12}s backwards"><div style="width:74px;height:74px;border-radius:18px;overflow:hidden;position:relative;flex:none">${photo(o[2],{w:160,style:'position:absolute;inset:0'})}</div><div style="flex:1"><div class="row sp"><b class="d" style="font-size:1.2rem">${o[0]}</b><b class="d" style="font-size:1.4rem">${o[1]}%</b></div><div class="vb mt8"><i data-w="${o[1]}" data-delay="${400+j*200}"></i></div></div></div>`).join('')}<div class="row sp"><div class="row g8">${avstack([P.omar,P.rana,P.dana,P.yousef,P.tarek,P.me],'sm')}<span class="sm b">6 of 6 voted</span></div><span class="stamp" style="color:var(--cob);font-size:1rem;border-width:3px">winner</span></div></div>`;
 if(i===3) return `<div class="demo" style="background:var(--paper);min-height:400px"><div style="position:relative;height:350px">
   <div class="pola" style="position:absolute;left:0;top:10px;width:190px;rotate:-6deg;animation:demoin .6s backwards"><div class="ph t">${photo('castle',{w:300,style:'position:absolute;inset:0'})}</div><span class="cap2">top tower</span></div>
   <div class="pola" style="position:absolute;left:150px;top:60px;width:210px;rotate:5deg;animation:demoin .6s .15s backwards"><div class="ph ls" style="aspect-ratio:1/1">${photo('picnic',{w:300,style:'position:absolute;inset:0'})}</div><span class="cap2">lunch in the shade</span></div>
   <div class="sticky mint" style="position:absolute;left:30px;top:230px;width:160px;rotate:-4deg">best day ever ✿</div><span class="tape" style="left:60px;top:2px"></span><span class="tape" style="left:230px;top:50px;--r:8deg"></span></div></div>`;
 if(i===4) return `<div class="demo" style="background:var(--ink);color:#fff"><div class="row sp"><b class="d" style="font-size:1.4rem">Meet online</b><span class="chip mint sm"><span class="dot live"></span>Live in 10 min</span></div><div class="grid g2 mt16" style="gap:10px">${[P.omar,P.rana,P.dana,P.me].map(p=>`<div class="vtile">${av(p,'lg')}</div>`).join('')}</div><div class="row sp mt16"><span class="sm mut" style="color:#b8c0e0">Wed 7 Oct · 9:30 PM</span><span class="btn s y">${icon('video')}Join meeting</span></div></div>`;
 return `<div class="demo" style="background:var(--cob-l)"><div class="tix" style="width:100%;box-shadow:var(--sh)"><div class="l"><span class="cap mut">Final plan</span><h3 style="font-size:2rem;margin:10px 0 6px">Sufra Terrace</h3><p class="mut sm">Fri 9 Oct · 8:00 PM · Rainbow St</p><div style="margin-top:16px">${avstack([P.omar,P.rana,P.dana,P.yousef,P.tarek,P.me],'sm')}</div></div><div class="r"><div><span class="stamp" style="font-size:.8rem;border-width:3px">locked</span><div class="mt8" style="font-size:30px">✓</div></div></div><span class="notch a"></span><span class="notch b"></span></div><div class="mapbox mt16" style="height:150px">${mapSvg({w:600,h:200,pins:[[300,150,'#FF6A4D']],route:'M40 170C140 120 200 150 300 112'})}</div></div>`;
}
function homeFeatures(){
 S.feat=S.feat||0;
 return `<section class="sec feat" id="features"><div class="wide"><div class="cap" style="color:var(--cob)">Everything the group chat couldn’t do</div>
  <div class="fwords">${FEAT.map((f,i)=>`<button data-act="feat" data-i="${i}" class="${i===S.feat?'on':''}">${f[0]}</button>`).join('')}</div>
  <div class="fpanel" id="fpanel">${featPanel(S.feat)}</div></div></section>`;
}
function featPanel(i){ const f=FEAT[i]; return `<div class="txt"><h3 class="d" style="font-size:clamp(2rem,3.6vw,3.2rem);line-height:1;margin-bottom:16px">${f[1]}</h3><p style="font-size:1.15rem;max-width:40ch;color:var(--mut)">${f[2]}</p><div class="row g16 mt24"><a class="btn" href="#/register">Try it free</a><button class="btn ghost" data-act="feat" data-i="${(i+1)%FEAT.length}">Next ${icon('arrow')}</button></div></div>${featDemo(i)}`; }
ACT.feat=(el)=>{ S.feat=+el.dataset.i; $$('.fwords button').forEach((b,i)=>b.classList.toggle('on',i===S.feat)); $('#fpanel').innerHTML=featPanel(S.feat); hydrate(); };

const DISC=[
 ['Sufra Terrace','Food','terrace','Rainbow St','12–20 JD','12 min'],['Wadi Rummana Trail','Outdoors','hike1','Ajloun Reserve','9 JD','55 min'],['Strike Bowling Lounge','Activities','bowl1','Abdoun','7 JD','14 min'],
 ['Jerash Ruins','Culture','ruins2','Jerash','10 JD','50 min'],['Dice & Co. Café','Activities','games2','Jabal Weibdeh','5 JD','11 min'],['Darat al Funun','Culture','museum2','Jabal Amman','Free','9 min'],
 ['Hashem Restaurant','Food','falafel','Downtown','3–6 JD','16 min'],['Dead Sea Float','Outdoors','deadsea','Dead Sea','15 JD','55 min'],['Wadi Rum Camp','Outdoors','desert2','Wadi Rum','35 JD','4 h'],['Ajloun Castle','Culture','castle','Ajloun','3 JD','1 h']
];
function discCards(f){ return DISC.filter(d=>f==='All'||d[1]===f).map((d,i)=>`<a href="#/town" class="disc rv" style="--i:${i}" data-go="town">${photo(d[2],{cls:'zoom',w:600,inner:`<span class="chip sm but ov" style="left:14px;top:14px">${d[1]}</span><span class="chip sm ov" style="right:14px;top:14px">${d[5]}</span>`})}<div class="bd"><h4>${d[0]}</h4><div class="row sp mt8"><span class="sm mut">${icon('pin')} ${d[3]}</span><b class="sm">${d[4]}</b></div></div></a>`).join(''); }
function homeDiscover(){
 return `<section class="sec white" id="discover"><div class="wide"><div class="row sp w g24" style="align-items:flex-end"><div><div class="cap" style="color:var(--cob)">Place & activity discovery</div><h2 class="mt16">Not just restaurants.</h2></div>
  <div class="filters" id="dfil">${['All','Food','Outdoors','Culture','Activities'].map((f,i)=>`<button class="chip ${i===0?'on':''}" style="background:var(--fog)" data-act="disc" data-f="${f}">${f}</button>`).join('')}</div></div>
  <div class="hscroll mt24" id="drail">${discCards('All')}</div></div></section>`;
}
ACT.disc=(el)=>{ $$('#dfil .chip').forEach(c=>c.classList.toggle('on',c===el)); $('#drail').innerHTML=discCards(el.dataset.f); hydrate(); $$('#drail .rv').forEach(x=>x.classList.add('vis')); };

const TOWNCATS=[['Local favorites','Where locals actually eat and hang out','falafel','mezze','lanterns'],['Things to do','Easy first weekends in a new city','hike1','bowl1','games2'],['Cultural spots','History, art and quiet corners','ruins2','museum2','mural'],['Popular places to meet','Cafés and terraces made for groups','cafe','terrace','friends1']];
function homeTown(){
 return `<section class="sec town" id="town"><div class="wide"><div class="grid" style="grid-template-columns:1fr 1.4fr;gap:44px;align-items:center">
  <div><div class="cap" style="color:var(--ink)">New to town?</div><h2 class="mt16">Settling in is easier with people.</h2><p class="mt16" style="font-size:1.15rem;max-width:34ch">Discover places and activities that make settling into a new city a little easier — then turn them into a Gather.</p>
  <a class="btn k l mt24" href="#/town">Explore local picks ${icon('arrow')}</a>
  <div class="mapbox mt32 rv" style="height:190px;max-width:420px;rotate:-2deg;--rf:-2deg">${mapSvg({w:600,h:280,pins:[[150,200,'#FF6A4D'],[330,150,'#3347FF'],[470,220,'#3FAE84']],labels:[['DOWNTOWN',60,60],['RAINBOW ST',360,70],['ABDOUN',420,260]]})}</div></div>
  <div class="grid g2" style="gap:16px">${TOWNCATS.map((c,i)=>`<a class="ttile rv ${i%2?'r':'l'}" href="#/town" style="--i:${i};min-height:${i%2?300:260}px;margin-top:${i%2?30:0}px">${photo(c[2],{cls:'zoom',w:700,inner:'<div class="shade"></div>'})}<div><span class="cap" style="opacity:.8">0${i+1}</span><h4 class="d">${c[0]}</h4><small style="opacity:.85">${c[1]}</small></div></a>`).join('')}</div></div></div></section>`;
}
function homePricing(){
 return `<section class="sec mint" id="pricing-t"><div class="wide"><div class="grid" style="grid-template-columns:1fr 1fr;gap:50px;align-items:center">
  <div><div class="cap">Free for groups</div><h2 class="mt16">Plan as often as you like.</h2><p class="mt16" style="font-size:1.15rem;max-width:36ch">Creating a Gather is completely free. Places and partners pay a subscription to be found. No surprises.</p><div class="row g16 mt24 w"><a class="btn k l" href="#/register">Start free</a><a class="btn o l" href="#/pricing">See subscription</a></div></div>
  <div class="rv z" style="display:grid;justify-items:center"><div class="tix" style="rotate:-4deg"><div class="l"><span class="cap mut">Gather · starter pass</span><h3 style="font-size:2.4rem;margin:10px 0 4px">2 free tries</h3><p class="mut sm">Each Gather = one full plan, from invite to final plan.</p><div class="row g8 mt16"><span class="chip but">✓ unlimited friends</span><span class="chip lil">✓ photo gallery</span></div></div><div class="r"><div><b class="d" style="font-size:3.4rem">2</b><div class="cap" style="font-size:10px">left</div></div></div><span class="notch a"></span><span class="notch b"></span></div></div></div></div></section>`;
}
/* ---------- HERO STORY (scroll-driven) ----------
   The hero is a tall section with a sticky stage. Everything on screen is a pure
   function of scroll progress p∈[0,1], so scrolling back rewinds the story exactly.
   0.00–0.08  headline leaves, phone glides to centre
   0.08–0.43  group chat spirals; floating cards pop in beside specific messages
   0.43–0.60  Gather steps in; highlighted phrases lift out of the chat and become filters
   0.60–0.72  phone slides aside and turns into the Gather app; match score lands
   0.72–0.88  friends join, vote, plan locks
   0.88–1.00  the night becomes a memory + call to action                              */
const WA=[
 ['omar','so… friday? 👀'],
 ['rana','anywhere but the café again 😭','😂 3'],
 ['tarek','🍕?? 🍔?? 🌮??','🔥 2',1],
 ['omar','ok but WHO picks',null,1],
 ['me','not me. I picked last time 🙃','💀 4'],
 ['dana','I’m only free <mark class="hl" data-p="0">after 6</mark>'],
 ['yousef','nothing over <mark class="hl" data-p="1">20 JD</mark> pls','💯 2'],
 ['dana','poll?','👎 3'],
 ['rana','somewhere <mark class="hl" data-p="2">quiet</mark>, ideally <mark class="hl" data-p="2" data-2="1">outside</mark>','😮‍💨 2'],
 ['tarek','<mark class="hl" data-p="3">nowhere far</mark> pls, no car 😅'],
 ['gather','Okay, I’ve got this ✨']
];
const CAPS=[[.0,''],[.09,'the group chat · 6:42 PM'],[.29,'…and everyone has a different idea'],[.435,'…then Gather stepped in'],[.52,'4 messages became 4 filters'],[.63,'Gather found the place that fits'],[.745,'one tap each. nobody argues.'],[.865,'plan locked ✓'],[.9,'…and Friday becomes a memory 📸'],[.975,'now it’s your turn']];

/* ---------- NEW TO TOWN ---------- */
/* ---------- PRICING ---------- */
ACT.notify=()=>{ toast('You’re on the list (prototype)','mail'); };

/* ---------- AUTH ---------- */
function authShell(inner,variant='a'){
 const vis=`<div class="vis pxc"><a class="brand" href="#/" style="position:absolute;left:36px;top:30px;color:#fff;font-size:26px">${'<span class="mark"><i></i><i></i><i></i></span>'}Gather</a>
  <div class="deco px fl" data-d="14" style="left:8%;top:14%;width:190px;rotate:-7deg">${polaroid('hike2','golden hour',{w:380})}</div>
  <div class="deco px fl" data-d="-16" style="right:8%;top:10%;--i:2"><div class="pcard"><div class="ph" style="position:relative">${photo('terrace',{w:200,style:'position:absolute;inset:0;border-radius:0'})}</div><div><b>Sufra Terrace</b><small>94% group match</small></div></div></div>
  <div class="deco px fl" data-d="20" style="left:34%;top:34%;width:170px;rotate:6deg;--i:1">${polaroid('bowl2','strike night',{w:340})}</div>
  <div class="deco px fl" data-d="-10" style="right:10%;top:44%;--i:3"><div class="cons">FRI AFTER 6<i>${icon('check')}</i></div></div>
  <div class="deco px fl" data-d="12" style="left:10%;top:48%;--i:4"><div class="cons" style="background:var(--but)">UP TO 20 JD<i>${icon('check')}</i></div></div>
  <div style="position:relative;z-index:5;margin-top:240px"><div class="hand" style="font-size:2rem;color:var(--but)">Good people. Brighter plans.</div><h2 style="margin-top:12px;max-width:13ch">Six people, four opinions, one Friday night.</h2><p style="margin-top:14px;max-width:38ch;opacity:.85">Everyone adds when they’re free and what they want. Gather works out the rest.</p></div></div>`;
 return `<div class="page flush"><div class="auth">${vis}<div class="form"><div class="box">${inner}</div></div></div></div>`;
}
FORM.login=()=>go('dashboard'); FORM.register=()=>go('verify'); FORM.verify=()=>{ toast('Email verified — welcome!'); go('dashboard'); }; FORM.forgot=()=>{ toast('Reset link sent','mail'); go('reset'); }; FORM.reset=()=>{ toast('Password updated'); go('login'); };
ACT.resend=()=>toast('New code sent','mail');
/* ---------- 404 ---------- */
V['404']=()=>`<div class="nf pxc"><span class="n4 a px" data-d="14">4</span><span class="n4 b px" data-d="-14">40</span>
 <div style="position:absolute;right:28px;top:24px;font-weight:600">Sorry, this page doesn’t exist.</div>
 <div class="wrap" style="position:relative;z-index:4;text-align:left;padding:0 5vw"><div class="hand" style="font-size:2.4rem;rotate:-3deg">looks like this plan fell through…</div><h2 style="margin:12px 0 24px;max-width:12ch">Let’s find you a better one.</h2><div class="row g16 w"><a class="btn k l" href="#/">Back home</a><a class="btn w l" href="#/dashboard">Open dashboard</a></div></div></div>`;

/* ================= APP VIEWS: dashboard, rooms, create, invite, room ================= */
const typeOf=r=>TYPES[r.type]||TYPES.other;
const hostOf=r=>r.members.find(m=>m.host)||r.members[0];
const isHost=r=>{const h=hostOf(r);return h&&h.id==='me'};
const memObjs=r=>r.members.map(m=>({...person(m.id),...m}));
function roomsNeedingMe(){ return ROOMS.filter(r=>{const s=statusOf(r);return ['Add preferences','Vote now','See top 3','Invite members'].includes(s.cta)}); }

/* ---------- DASHBOARD ---------- */
/* ---------- ROOMS ---------- */
ACT.rfilter=el=>{ S.rfilter=el.dataset.k; rerender(); };
ACT.notif=()=>modal(`<div class="row sp"><h3 style="font-size:2rem">Notifications</h3><button data-act="close" class="chip" aria-label="Close">${icon('x')}</button></div><div class="mt16 col" style="gap:10px">${[['Omar submitted preferences','Friday Dinner Club · 2 min ago','omar'],['Your vote is needed','Ajloun Day Trip · 1 h ago','mariam'],['Recommendations are ready','Saturday Something Active · yesterday','dana'],['Yousef locked the plan','Umm Qais Sunset · 2 days ago','yousef']].map(n=>`<div class="contact" style="background:var(--fog)">${av(person(n[2]))}<div><b>${n[0]}</b><div class="xs mut">${n[1]}</div></div></div>`).join('')}</div>`);

/* ---------- CREATE (4 steps) ---------- */
const CREATE_STEPS=['Basics','Type','When & where','Review'];
const COVERS=['#3347FF','#FF6A4D','#8CE7C0','#FFE17A','#C9C2FF','#0E1630'];
function createTicket(){
  const c=S.create,t=TYPES[c.type];
  return `<div class="tick" style="background:${c.cover}${['#FFE17A','#8CE7C0','#C9C2FF'].includes(c.cover)?';color:var(--ink)':''}" id="tkt"><div class="row sp"><span class="cap" style="opacity:.8">Gather · new plan</span>${icon(t.ic)}</div>
   <h3 style="font-size:2.1rem;margin:18px 0 6px;min-height:2.2em" id="tk-name">${esc(c.name||'Untitled Gather')}</h3><p class="sm" style="opacity:.85">${t.short} · ${esc(c.city)}</p>
   <div class="perf"></div><div class="row sp"><div><div class="cap" style="opacity:.7;font-size:10px">When</div><b class="d" style="font-size:1.3rem">${esc(c.from)} – ${esc(c.to)}</b></div><div><div class="cap" style="opacity:.7;font-size:10px">Where</div><b class="d" style="font-size:1.3rem">${esc(c.area.split(',')[0])}</b></div></div><div class="bars"></div></div>`;
}
ACT.ccover=el=>{ S.create.cover=el.dataset.k; rerender(); };
ACT.ctype=el=>{ S.create.type=el.dataset.k; rerender(); };
ACT.cnext=()=>{ const n=+(CUR.args[0]||1); if(n===1&&!S.create.name){ S.create.name='Friday Dinner Club'; } go('create/'+Math.min(4,n+1)); };
ACT.cback=()=>{ const n=+(CUR.args[0]||1); if(n===1) go('dashboard'); else go('create/'+(n-1)); };
ACT.ccreate=()=>{ const c=S.create; const id='r'+(ROOMS.length+1);
  ROOMS.unshift({id,name:c.name||'Untitled Gather',type:c.type,city:c.city,area:c.area,note:c.note||'',stage:'setup',created:'Oct 8',window:`${c.from} – ${c.to}`,date:c.from,time:'8:00 PM',members:[mem(P.me,{host:true})],votes:{},winner:null,meet:{on:false}});
  S.tries.left=Math.max(0,S.tries.left-1); confetti(70); toast('Gather created — now invite your group'); go('invite/'+id); };

/* ---------- INVITE ---------- */
ACT.copylink=()=>toast('Invite link copied','copy');
ACT.invite1=el=>{ const p=el.dataset.p, r=room(el.dataset.r); if(r.members.some(m=>m.id===p)) return; S.inv.sent[p+r.id]=true; r.members.push(mem(person(p),{joined:true,prefs:false})); toast(person(p).name+' joined the room','users'); rerender(); };
ACT.addinv=el=>{ const i=$('#invname'); if(!i.value.trim()) return toast('Type a name or email first','mail'); toast('Invite sent to '+i.value.trim(),'mail'); i.value=''; };

/* ---------- ROOM ---------- */
function constraintsFor(r){
  const np=r.members.filter(m=>m.prefs).length,n=r.members.length;
  return [['Everyone free',r.window.replace(/^[A-Za-z]+ /,'').replace(/^\d+ \w+, /,'')||r.window,'cal'],['Budget cap (lowest max)','20 JD pp','wallet'],['Setting','Outdoor preferred · 4 of '+n,'sun'],['Mood','Quiet · 5 of '+n,'heart'],['Area',r.area,'pin'],['Dietary','Vegetarian options','food']];
}
function meetCard(r){
  const m=r.meet||{}; if(!m.on) return `<div class="meet rv"><span class="cap" style="opacity:.7">Meet online</span><h3 style="font-size:1.8rem;margin:10px 0">Plan it on a call?</h3><p class="sm" style="opacity:.75">Add a quick meeting for the group — date, time and one link.</p><button class="btn y mt16" data-act="addmeet" data-r="${r.id}">${icon('video')}Schedule a meeting</button></div>`;
  const ms=memObjs(r).slice(0,4);
  return `<div class="meet rv"><div class="row sp"><span class="chip mint sm"><span class="dot live"></span>Meet online</span>${icon('video')}</div>
   <h3 style="font-size:1.9rem;margin:14px 0 4px">${esc(m.date)} · ${esc(m.time)}</h3><p class="sm" style="opacity:.7">${icon('link')} ${esc(m.link)}</p>
   <div class="grid g2 mt16" style="gap:8px">${ms.map((p,i)=>`<div class="vtile ${i===0?'pulse':''}">${av(p,'lg')}<span class="xs" style="position:absolute;left:10px;bottom:8px;opacity:.8">${p.name.split(' ')[0]}</span></div>`).join('')}</div>
   <div class="row sp mt16"><span class="sm" style="opacity:.75">${memObjs(r).length} invited</span><button class="btn y" data-act="joinmeet">${icon('video')}Join meeting</button></div></div>`;
}
ACT.addmeet=el=>{ const r=room(el.dataset.r); r.meet={on:true,date:'Sat 10 Oct',time:'8:30 PM',link:'meet.gather.app/'+r.id+'-new'}; toast('Meeting added to the room','video'); rerender(); };
ACT.joinmeet=()=>toast('Prototype — opens the meeting link','video');
ACT.nudge=el=>toast('Nudged '+el.dataset.n,'bell');
ACT.soon=el=>toast(el.dataset.msg||'Prototype','ext');
ACT.simprefs=el=>{ const r=room(el.dataset.r); r.members.forEach(m=>m.prefs=true); toast('Everyone submitted'); rerender(); };

/* ================= PLAN VIEWS: preferences (6 steps), combine, recs, vote, final ================= */
const PF_STEPS=['Availability','Budget','Preferences','Location','Details','Review'];
const DOWN=['Thu','Fri','Sat','Sun','Mon','Tue','Wed'];
const dname=d=>DOWN[(d-1)%7];
const hfmt=h=>{ h=Math.round(h); if(h===24||h===0) return '12:00 AM'; const x=h%12||12; return x+':00 '+(h>=12?'PM':'AM'); };
const hshort=h=>{ h=Math.round(h); if(h===24) return '12 AM'; const x=h%12||12; return x+(h>=12?' PM':' AM'); };
const HMIN=9,HMAX=24;
const SEED='I’m free Friday after 6, under 20 JD, somewhere quiet with outdoor seating, and I don’t want to drive too far.';
function pref(){
  if(!S.pref) S.pref={av:{9:[18,22],10:[14,20]},apply:false,budget:20,sel:{cuisine:['Levantine'],diet:['Vegetarian options'],mood:['Quiet'],env:['Outdoor'],kind:['History'],walk:['Moderate'],len:['Full day'],act:['Hiking'],inout:['Outdoor'],level:['Moderate'],vibe:['Chill']},area:'Jabal Amman',radius:12,text:SEED,cons:parseText(SEED),pfDir:'f'};
  return S.pref;
}
const PFBG=[['var(--lil)','var(--ink)','#C9C2FF'],['var(--but)','var(--ink)','#FFE17A'],['var(--mint)','var(--ink)','#8CE7C0'],['var(--cob)','#fff','#3347FF'],['var(--coral)','#fff','#FF6A4D'],['var(--but)','var(--ink)','#FFE17A']];

const PCFG={
 restaurant:{q:'What are you in the mood for?',groups:[
  {g:'cuisine',t:'Cuisine',multi:1,kind:'pick',o:[['Levantine','mezze'],['Grill','platter'],['Vegetarian','falafel'],['Street food','market1'],['Café & dessert','coffee2'],['Anything','friends1']]},
  {g:'diet',t:'Dietary needs',multi:1,kind:'tog',o:[['Vegetarian options','food'],['Vegan','heart'],['Halal','shield'],['Gluten-free','tag'],['Allergies','bell']]},
  {g:'mood',t:'Atmosphere',multi:1,kind:'pick',o:[['Quiet','cafe'],['Lively','friends2'],['Rooftop','skyline'],['Garden','terrace']]},
  {g:'env',t:'Indoor or outdoor',kind:'tog',o:[['Indoor','home'],['Outdoor','sun'],['Either','shuffle']]}]},
 activity:{q:'What gets you moving?',groups:[
  {g:'act',t:'Type of activity',multi:1,kind:'pick',o:[['Hiking','hike1'],['Sports','bowl1'],['Games','games1'],['Workshops','museum3'],['Water','deadsea'],['Cycling','hike3']]},
  {g:'inout',t:'Indoor or outdoor',kind:'tog',o:[['Indoor','home'],['Outdoor','sun'],['Either','shuffle']]},
  {g:'level',t:'Intensity',kind:'tog',o:[['Chill','moon'],['Moderate','run'],['Intense','flag']]}]},
 tourism:{q:'What do you want to see?',groups:[
  {g:'kind',t:'What draws you in',multi:1,kind:'pick',o:[['History','ruins2'],['Culture','museum2'],['Nature','forest'],['Food','market1'],['Adventure','desert1'],['Relaxation','deadsea'],['Landmarks','castle'],['Hidden gems','mural']]},
  {g:'len',t:'How long',kind:'tog',o:[['Half day','clock'],['Full day','sun'],['Weekend','moon']]},
  {g:'walk',t:'Walking level',kind:'tog',o:[['Easy','heart'],['Moderate','run'],['Hard','mountain']]}]},
 other:{q:'What’s the vibe?',groups:[
  {g:'vibe',t:'Vibe',multi:1,kind:'pick',o:[['Chill','picnic'],['Active','hike3'],['Creative','museum3'],['Celebrate','friends2'],['Study','cafe'],['Family','friends4']]},
  {g:'inout',t:'Indoor or outdoor',kind:'tog',o:[['Indoor','home'],['Outdoor','sun'],['Either','shuffle']]}]}
};

/* ---------- shell ---------- */
ACT.pnext=el=>{ pref().pfDir='f'; go(`prefs/${el.dataset.r}/${+el.dataset.n+1}`); };
ACT.pback=el=>{ const n=+el.dataset.n; if(n===1) return go('room/'+el.dataset.r); pref().pfDir='b'; go(`prefs/${el.dataset.r}/${n-1}`); };
ACT.pjump=el=>{ pref().pfDir=+el.dataset.n<+CUR.args[1]?'b':'f'; go(`prefs/${CUR.args[0]}/${el.dataset.n}`); };
ACT.psubmit=el=>{ const r=room(el.dataset.r); const me=r.members.find(m=>m.id==='me'); if(me) me.prefs=true; S.pref.pfDir='f'; confetti(90); toast('Preferences submitted — nice one'); const all=r.members.every(m=>m.prefs);
  const m=modal(`<div class="center"><div style="font-size:64px">✦</div><h2 style="font-size:2.8rem;margin:10px 0">You’re in.</h2><p class="mut">${all?'Everyone has submitted. Time to find your top 3.':'Your preferences are with the group. We’ll let you know when everyone’s done.'}</p><div class="row g16 mt24" style="justify-content:center"><a class="btn w" href="#/room/${r.id}" data-act="close">Back to room</a>${all?`<a class="btn" href="#/combine/${r.id}" data-act="close">Find the top 3 ${icon('arrow')}</a>`:''}</div></div>`); };

/* ---------- 1 · availability ---------- */
function pfAvail(r,p){
  const sel=Object.keys(p.av).map(Number).sort((a,b)=>a-b); const blanks=3; const days=[];
  for(let i=0;i<blanks;i++) days.push('<button class="off" disabled aria-hidden="true"></button>');
  for(let d=1;d<=31;d++){ const off=d<8, on=sel.includes(d), win=[9,10,11].includes(d);
    days.push(`<button class="${off?'off':''} ${on?'on':''} ${win&&!on?'win':''} ${d===8?'today':''}" data-act="pday" data-d="${d}">${d}</button>`); }
  return `<div class="cap" style="opacity:.7">Step 1 of 6</div><h1 class="pfq" style="--i:0">When are you free?</h1><p class="pfsub" style="--i:1">Tap every day that could work, then set your hours. Gather looks for the overlap with everyone else.</p>
   <div class="grid mt32" style="grid-template-columns:minmax(0,1.15fr) minmax(0,1fr);gap:28px;align-items:start;--i:2">
    <div class="cal"><div class="head"><div><b class="d" style="font-size:2rem">October 2026</b><div class="sm mut">Lilac days are when the group is looking</div></div><span class="chip but">${sel.length} selected</span></div><div class="dow">${['Mon','Tue','Wed','Thu','Fri','Sat','Sun'].map(x=>`<span>${x}</span>`).join('')}</div><div class="days mt8">${days.join('')}</div></div>
    <div class="col" style="gap:14px">${sel.length?`<label class="row g8 sm b" style="background:#ffffffcc;border-radius:99px;padding:10px 16px;width:max-content;color:var(--ink)"><button class="sw ${p.apply?'on':''}" data-act="papply" aria-label="Apply to all"></button>Apply these hours to all selected days</label>`:''}
     ${sel.map(d=>hoursCard(d,p)).join('')||`<div class="hours center" style="padding:44px 20px;color:var(--ink)"><div style="font-size:42px">📅</div><h3 class="mt8">Pick a day to start</h3><p class="mut sm mt8">Choose one or more dates on the calendar, then drag the handles to set your hours.</p></div>`}</div></div>`;
}
function hoursCard(d,p){ const [a,b]=p.av[d]; const L=(HMAX-HMIN);
  return `<div class="hours" style="color:var(--ink)" data-hc="${d}"><div class="row sp"><div><b class="d" style="font-size:1.6rem">${{Thu:'Thursday',Fri:'Friday',Sat:'Saturday',Sun:'Sunday',Mon:'Monday',Tue:'Tuesday',Wed:'Wednesday'}[dname(d)]} ${d}</b><div class="d" style="font-size:1.1rem;margin-top:4px" data-lab="${d}">${hfmt(a)} → ${hfmt(b)}</div></div><button class="chip sm" data-act="pday" data-d="${d}" aria-label="remove">${icon('x')}</button></div>
   <div class="track" data-d="${d}"><div class="rail2"></div><div class="fill" style="left:${(a-HMIN)/L*100}%;width:${(b-a)/L*100}%"></div><div class="th" data-t="0" style="left:${(a-HMIN)/L*100}%"></div><div class="th" data-t="1" style="left:${(b-HMIN)/L*100}%"></div></div>
   <div class="ticks"><span>9 AM</span><span>1 PM</span><span>5 PM</span><span>9 PM</span><span>12 AM</span></div></div>`; }
ACT.pday=el=>{ const d=+el.dataset.d, p=pref(); if(p.av[d]) delete p.av[d]; else { const ref=Object.values(p.av)[0]; p.av[d]=ref?[...ref]:[18,22]; } rerender(); };
ACT.papply=()=>{ const p=pref(); p.apply=!p.apply; if(p.apply){ const ref=Object.values(p.av)[0]; if(ref) Object.keys(p.av).forEach(k=>p.av[k]=[...ref]); } rerender(); };
function bindTracks(){
  let drag=null;
  const L=HMAX-HMIN;
  const paint=d=>{ const p=pref(), [a,b]=p.av[d]; const tr=$(`.track[data-d="${d}"]`); if(!tr) return; const f=$('.fill',tr), ths=$$('.th',tr); f.style.left=(a-HMIN)/L*100+'%'; f.style.width=(b-a)/L*100+'%'; ths[0].style.left=(a-HMIN)/L*100+'%'; ths[1].style.left=(b-HMIN)/L*100+'%'; const lab=$(`[data-lab="${d}"]`); if(lab) lab.textContent=hfmt(a)+' → '+hfmt(b); };
  const down=e=>{ const th=e.target.closest('.th'); if(!th) return; const tr=th.closest('.track'); drag={d:+tr.dataset.d,t:+th.dataset.t,tr}; th.setPointerCapture&&th.setPointerCapture(e.pointerId); e.preventDefault(); };
  const move=e=>{ if(!drag) return; const rc=drag.tr.getBoundingClientRect(); const h=clamp(Math.round(HMIN+(e.clientX-rc.left)/rc.width*L),HMIN,HMAX); const p=pref(); const v=p.av[drag.d]; if(drag.t===0) v[0]=Math.min(h,v[1]-1); else v[1]=Math.max(h,v[0]+1); paint(drag.d); if(p.apply) Object.keys(p.av).forEach(k=>{ p.av[k]=[...v]; paint(k); }); };
  const up=()=>{ drag=null; };
  document.addEventListener('pointerdown',down); document.addEventListener('pointermove',move); document.addEventListener('pointerup',up);
  onClean(()=>{ document.removeEventListener('pointerdown',down); document.removeEventListener('pointermove',move); document.removeEventListener('pointerup',up); });
}

/* ---------- 2 · budget ---------- */
function pfBudget(r,p){
  const others=[['Omar',25],['Rana',30],['Dana',20],['Yousef',35],['Tarek',22]]; const cap=Math.min(p.budget,...others.map(o=>o[1]));
  const sample=[['Hashem','falafel',5],['Nour Café','cafe',14],['Sufra Terrace','terrace',20],['Kanoon Grill','platter',25],['Rooftop Tasting','skyline',35]];
  return `<div class="cap" style="opacity:.7">Step 2 of 6</div><h1 class="pfq">What’s your budget?</h1><p class="pfsub">The most you’d happily spend, per person. Nobody gets pushed past their limit.</p>
   <div class="grid mt32" style="grid-template-columns:minmax(0,1.2fr) minmax(0,1fr);gap:34px;align-items:center">
    <div><div class="cap" style="opacity:.7">Up to</div><div class="bignum"><span id="bnum">${p.budget}</span><small>JD<br>per person</small></div>
     <input class="rangebig mt24" id="brange" type="range" min="5" max="60" step="1" value="${p.budget}" style="--v:${(p.budget-5)/55*100}%"><div class="ticks" style="color:var(--ink);opacity:.7"><span>5 JD</span><span>20</span><span>40</span><span>60 JD</span></div>
     <div class="row g8 mt24" style="background:#ffffffcc;border-radius:20px;padding:14px 18px">${icon('lock')}<span class="sm b" style="color:var(--ink)">This becomes a hard group limit — Gather only shows places everyone can afford.</span></div></div>
    <div class="card" style="color:var(--ink);rotate:1.5deg"><div class="row sp"><b class="d" style="font-size:1.4rem">Everyone’s limits</b><span class="chip but">group cap <b id="gcap">${cap}</b> JD</span></div>
      <div class="dots mt16" id="bdots">${others.map(o=>`<div class="d" style="background:var(--lil);display:grid;place-items:center;font:800 15px var(--disp)">${o[0][0]}<span style="position:absolute;bottom:-18px;font:600 10px var(--body)">${o[1]}</span></div>`).join('')}<div class="d" style="background:var(--ink);color:#fff;display:grid;place-items:center;font:800 15px var(--disp)">You<span id="mybud" style="position:absolute;bottom:-18px;font:600 10px var(--body);color:var(--ink)">${p.budget}</span></div></div>
      <div class="lbl" style="margin-top:44px">Places that fit <small>at ${'<span id="gcap2">'+cap+'</span>'} JD</small></div>
      <div class="row g8 w" id="bplaces">${sample.map(s=>`<div class="bp" data-pr="${s[2]}" style="width:90px;transition:.5s var(--spring);${s[2]>cap?'opacity:.25;filter:grayscale(1);scale:.85':''}"><div style="height:70px;border-radius:16px;overflow:hidden;position:relative">${photo(s[1],{w:200,style:'position:absolute;inset:0'})}</div><div class="xs b mt8">${s[0]}</div><div class="xs mut">${s[2]} JD</div></div>`).join('')}</div></div></div>`;
}
document.addEventListener('input',e=>{
  if(e.target.id==='brange'){ const p=pref(); p.budget=+e.target.value; e.target.style.setProperty('--v',(p.budget-5)/55*100+'%'); $('#bnum').textContent=p.budget; $('#mybud').textContent=p.budget; const cap=Math.min(p.budget,20); $('#gcap').textContent=cap; $('#gcap2').textContent=cap; $$('#bplaces .bp').forEach(b=>{ const out=+b.dataset.pr>cap; b.style.opacity=out?.25:1; b.style.filter=out?'grayscale(1)':'none'; b.style.scale=out?.85:1; }); }
  if(e.target.id==='rrange'){ const p=pref(); p.radius=+e.target.value; e.target.style.setProperty('--v',(p.radius-2)/38*100+'%'); const c=$('.mapr'); c&&c.setAttribute('r',p.radius*6.5); const l=$('#rlab'); l&&(l.textContent=p.radius); }
  if(e.target.id==='aitext'){ const p=pref(); p.text=e.target.value; clearTimeout(window._ait); window._ait=setTimeout(()=>{ p.cons=parseText(p.text); paintCons(true); },380); }
});

/* ---------- 3 · what do you want ---------- */
function pfWant(r,p){
  const cfg=PCFG[r.type]||PCFG.other;
  return `<div class="cap" style="opacity:.7">Step 3 of 6 · ${typeOf(r).short}</div><h1 class="pfq">${cfg.q}</h1><p class="pfsub">Tap everything that sounds good. Selections feed the soft wishes — more overlap, higher match.</p>
   ${cfg.groups.map(g=>`<div class="lbl">${g.t}${g.multi?'<small>pick any</small>':'<small>pick one</small>'}</div>${g.kind==='pick'?`<div class="grid" style="grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:16px">${g.o.map((o,i)=>`<button class="pick ${(p.sel[g.g]||[]).includes(o[0])?'on':''}" data-act="psel" data-g="${g.g}" data-k="${o[0]}" data-m="${g.multi?1:0}" style="--i:${i}">${photo(o[1],{w:500,inner:'<div class="shade"></div>'})}<span class="ck">${icon('check')}</span><span class="sp">✦</span><div><h4>${o[0]}</h4></div></button>`).join('')}</div>`:`<div class="bigtog">${g.o.map(o=>`<button class="${(p.sel[g.g]||[]).includes(o[0])?'on':''}" data-act="psel" data-g="${g.g}" data-k="${o[0]}" data-m="${g.multi?1:0}">${icon(o[1])}${o[0]}</button>`).join('')}</div>`}`).join('')}`;
}
ACT.psel=el=>{ const p=pref(), g=el.dataset.g, k=el.dataset.k, a=p.sel[g]||(p.sel[g]=[]); const i=a.indexOf(k); if(el.dataset.m==='1'){ i>=0?a.splice(i,1):a.push(k); } else p.sel[g]=[k]; rerender(); };

/* ---------- 4 · location ---------- */
const AREAS_AMMAN=[['Jabal Amman',48,42],['Abdoun',28,60],['Downtown',64,64],['Jabal Weibdeh',62,30],['Sweifieh',18,76],['Khalda',16,28]];
const AREAS_TRIP=[['Amman',50,60],['Zarqa',68,36],['Irbid',32,20],['Madaba',34,82]];
function pfWhere(r,p){
  const trip=r.type==='tourism', areas=trip?AREAS_TRIP:AREAS_AMMAN; const cur=areas.find(a=>a[0]===p.area)||areas[0]; const W=700,H=480; const cx=cur[1]/100*W, cy=cur[2]/100*H;
  return `<div class="cap" style="opacity:.8">Step 4 of 6</div><h1 class="pfq">${trip?'Where are you leaving from?':'Where do you want to be?'}</h1><p class="pfsub" style="color:#fff">${trip?'Pick your starting point and how long you’d travel.':'Pick the area you like most and how far you’d go.'}</p>
   <div class="grid mt32" style="grid-template-columns:minmax(0,1.5fr) minmax(0,1fr);gap:28px;align-items:start">
    <div class="mapbox" style="height:min(540px,62vh);box-shadow:0 30px 70px #0006">${mapSvg({w:W,h:H,center:[cx,cy],radius:p.radius*6.5,pins:[[cx,cy+4,'#FF6A4D']],labels:areas.map(a=>[a[0].toUpperCase(),a[1]/100*W-30,a[2]/100*H+34,11])})}
      ${areas.map(a=>`<button class="chip sm ${a[0]===cur[0]?'ink':''}" data-act="parea" data-a="${a[0]}" style="position:absolute;left:${a[1]}%;top:${a[2]}%;translate:-50% -50%;${a[0]===cur[0]?'opacity:0':'box-shadow:0 6px 16px #0003'}">${a[0]}</button>`).join('')}
      <div class="hud" style="left:16px;bottom:16px">${sticker(icon('pin')+' '+cur[0],'','background:var(--but);color:var(--ink)')}</div></div>
    <div class="col" style="gap:18px"><div class="card" style="color:var(--ink)"><div class="cap mut">${trip?'Leaving from':'Preferred area'}</div><b class="d" style="font-size:2.4rem;display:block;margin:8px 0 18px">${cur[0]}</b>
      <div class="cap mut">${trip?'Max travel time':'How far will you go?'}</div><div class="bignum" style="font-size:5rem;margin:6px 0 10px"><span id="rlab">${p.radius}</span><small style="font-size:.28em">${trip?'min':'km'}</small></div>
      <input class="rangebig" id="rrange" type="range" min="2" max="40" value="${p.radius}" style="--v:${(p.radius-2)/38*100}%"><div class="ticks"><span>close</span><span>${trip?'1 h':'20 km'}</span><span>far</span></div></div>
     <div class="row g8" style="background:#ffffff26;border-radius:20px;padding:14px 18px">${icon('compass')}<span class="sm b">Gather weighs travel time for the whole group, not just you.</span></div></div></div>`;
}
ACT.parea=el=>{ pref().area=el.dataset.a; rerender(); };

/* ---------- 5 · details / AI ---------- */
const EXAMPLE='I’m free Friday after 6, max 15 JD, somewhere quiet with outdoor seating, and I don’t want to drive too far.';
function parseText(t){ const s=t.toLowerCase(),o=[];
  for(const [k,l] of [['fri','FRIDAY'],['sat','SATURDAY'],['sun','SUNDAY'],['thu','THURSDAY']]) if(new RegExp('\\b'+k).test(s)){ const m=s.match(/(after|before)\s*(\d{1,2})/); o.push(l+(m?` ${m[1].toUpperCase()} ${m[2]}`:'')); break; }
  const b=s.match(/(?:max|under|up to|below|less than)\D{0,6}(\d{1,3})/)||s.match(/(\d{1,3})\s*(?:jd|dinar)/); if(b) o.push('MAX '+b[1]+' JD');
  if(/quiet|calm|peaceful/.test(s)) o.push('QUIET'); if(/outdoor|outside|terrace|garden/.test(s)) o.push('OUTDOOR'); else if(/indoor/.test(s)) o.push('INDOOR');
  if(/not (too )?far|nearby|close|short drive|don'?t want to drive|near/.test(s)) o.push('NEARBY'); if(/vegan/.test(s)) o.push('VEGAN'); else if(/vegetarian/.test(s)) o.push('VEGETARIAN');
  if(/cheap|affordable/.test(s)) o.push('BUDGET FRIENDLY'); if(/view|sunset/.test(s)) o.push('GOOD VIEWS'); if(/hike|hiking|walk/.test(s)) o.push('WALKING'); if(/group|big table|lots of us/.test(s)) o.push('GOOD FOR GROUPS'); if(/halal/.test(s)) o.push('HALAL');
  return o; }
const CCLS=['','cob','coral','mint','but'];
function consHtml(p,anim){ return p.cons.map((c,i)=>`<span class="cchip ${CCLS[i%5]}" style="${anim?'':'animation:none'};--i:${i}"><i>${icon('check')}</i>${esc(c)}<button data-act="rmcons" data-i="${i}" aria-label="remove">${icon('x')}</button></span>`).join('')||'<span class="sm" style="opacity:.85">Your constraints will pop up here as you type…</span>'; }
function paintCons(anim){ const el=$('#aichips'); if(el) el.innerHTML=consHtml(pref(),anim); }
function pfDetails(r,p){
  return `<div class="cap" style="opacity:.8">Step 5 of 6 · optional</div><h1 class="pfq" style="color:#fff">Anything else?</h1><p class="pfsub">Say it the way you’d say it to a friend. Gather turns it into limits the group can compare.</p>
   <div class="ai-wrap mt32"><div class="aibox" style="color:var(--ink)"><div class="row sp"><span class="chip sm lil">${icon('spark')}Gather AI</span><button class="chip sm line" data-act="aiexample">Try an example</button></div><textarea id="aitext" placeholder="${esc(EXAMPLE)}">${esc(p.text)}</textarea><div class="row sp"><span class="xs mut">${icon('mic')} Voice input coming soon</span><span class="xs mut">Edit or remove anything on the right</span></div></div>
    <div><div class="row g8" style="margin-bottom:16px">${icon('arrow')}<span class="hand" style="font-size:2rem;rotate:-3deg">what Gather understood</span></div><div class="row g16 w" id="aichips" style="align-items:flex-start;gap:14px">${consHtml(p,false)}</div></div></div>`;
}
ACT.aiexample=()=>{ const p=pref(); p.text=EXAMPLE; $('#aitext').value=EXAMPLE; p.cons=parseText(EXAMPLE); paintCons(true); };
ACT.rmcons=el=>{ const p=pref(); p.cons.splice(+el.dataset.i,1); paintCons(false); };

/* ---------- 6 · review ---------- */
function pfReview(r,p){
  const av=Object.keys(p.av).map(Number).sort((a,b)=>a-b).map(d=>`${dname(d)} ${d} · ${hshort(p.av[d][0])} – ${hshort(p.av[d][1])}`);
  const all=Object.entries(p.sel).filter(([g])=>!['diet'].includes(g)).flatMap(([,v])=>v);
  const cfgg=(PCFG[r.type]||PCFG.other).groups.map(g=>g.g); const mine=cfgg.filter(g=>g!=='diet').flatMap(g=>p.sel[g]||[]); const diet=(p.sel.diet||[]).filter(()=>r.type==='restaurant');
  const other=[...diet,...p.cons.filter(c=>!/^(FRIDAY|SATURDAY|SUNDAY|THURSDAY|MAX)/.test(c)).map(c=>c[0]+c.slice(1).toLowerCase())];
  const row=(k,v,n,ic)=>`<div class="sec2"><span class="cap">${k}</span><div class="v">${v}</div><button class="ed" data-act="pjump" data-n="${n}">Edit</button></div>`;
  return `<div class="cap" style="opacity:.7">Step 6 of 6</div><h1 class="pfq">Looks right?</h1><p class="pfsub">One last look before you send it to the room.</p>
   <div class="grid mt32" style="grid-template-columns:minmax(0,1.3fr) minmax(0,.7fr);gap:30px;align-items:start"><div class="pcn" style="color:var(--ink)"><span class="stamp" style="position:absolute;right:26px;top:22px;color:var(--cob);font-size:1rem;rotate:6deg">your plan</span><div class="cap mut" style="margin-bottom:6px">Your plan preferences</div>
     ${row('Available',av.join('<br>')||'—',1)}${row('Budget','Up to '+p.budget+' JD',2)}${row('Interests',(mine.join(' · '))||'—',3)}${row('Area',esc(p.area)+' · within '+p.radius+(r.type==='tourism'?' min':' km'),4)}${row('Other',other.join(' · ')||'Nothing extra',5)}</div>
    <div class="col" style="gap:16px"><div class="card ink" style="rotate:-2deg"><span class="cap" style="opacity:.7">What happens next</span><ol class="rail mt16" style="padding:0">${['Your answers join the room','Gather combines the group','Top 3 places appear','Everyone votes'].map((t,i)=>`<li class="${i===0?'now':''}"><span class="mk">${i+1}</span><b style="color:#fff;font-size:14px">${t}</b></li>`).join('')}</ol></div><div class="row g8 sm b" style="color:var(--ink)">${icon('lock')}You can edit until everyone has submitted.</div></div></div>`;
}
/* ================= COMBINE ================= */
/* ================= RECOMMENDATIONS ================= */
const mapPins=(recs)=>[[170,300,'#FF6A4D',17,'1'],[420,200,'#3347FF',17,'2'],[540,340,'#3FAE84',17,'3']];
ACT.openvote=el=>{ const r=room(el.dataset.r); r.stage='vote'; if(!r.votes||r.stage!=='vote'||true){ r.votes=r.votes||{}; } confetti(30); go('vote/'+r.id); };

/* ================= VOTING ================= */
function voteState(r){
  const R=roomRecs(r), allowed=r.revote||[0,1,2]; const total=r.members.length, entries=Object.entries(r.votes||{}); const voted=entries.length, complete=voted===total;
  const counts=[0,0,0]; entries.forEach(([,v])=>counts[v]++); const max=Math.max(...counts); const top=counts.map((c,i)=>c===max?i:-1).filter(i=>i>=0); const tie=complete&&top.length>1; const winner=complete&&!tie?top[0]:null;
  return {R,allowed,total,voted,complete,counts,max,top,tie,winner};
}
ACT.castvote=el=>{ const r=room(el.dataset.r); if(voteState(r).complete) return; r.votes.me=+el.dataset.i; const v=voteState(r); toast(v.complete?'That was the last vote — results revealed':'Vote cast — results stay sealed','vote'); if(v.complete) confetti(40); rerender(); };
ACT.simvotes=el=>{ const r=room(el.dataset.r); const al=r.revote||[0,1,2]; r.members.forEach((m,i)=>{ if(!(m.id in r.votes)) r.votes[m.id]=al[i%3===2?Math.min(1,al.length-1):0]; }); if(voteState(r).complete) confetti(40); rerender(); };
ACT.simtie=el=>{ const r=room(el.dataset.r); const al=r.revote||[0,1,2]; const n=r.members.length, h=Math.floor(n/2); r.votes={}; r.members.forEach((m,i)=>{ r.votes[m.id]= i<h?al[0]:i<2*h?al[1]:(al[2]!==undefined?al[2]:al[0]); }); rerender(); };
ACT.revote=el=>{ const r=room(el.dataset.r); r.revote=el.dataset.top.split(',').map(Number); r.votes={}; toast('Revote started — only tied options remain','shuffle'); rerender(); };
ACT.resetvotes=el=>{ const r=room(el.dataset.r); r.votes=r.id==='r2'?{mariam:0,sara:0,yasmeen:1}:{}; r.revote=null; rerender(); };
ACT.lockplan=el=>{ const r=room(el.dataset.r); r.winner=+el.dataset.w; r.stage='final'; go('final/'+r.id); };

/* ================= FINAL PLAN ================= */
ACT.complete=el=>{ const r=room(el.dataset.r); const x=roomRecs(r)[r.winner==null?0:r.winner]; r.stage='done';
  if(!ARCHIVE.some(a=>a.id==='a-'+r.id)) ARCHIVE.unshift({id:'a-'+r.id,name:r.name,type:r.type,place:x.name,location:x.area,date:'8 Oct 2026',mon:'Oct 2026',ph:x.ph,members:r.members.map(m=>m.id),note:'Just happened — add the first memory.',photos:[{id:'n1',k:x.ph,cap:'We made it',people:[],loc:x.area,lay:'ls'},{id:'n2',k:'friends1',cap:'The whole crew',people:[],loc:x.area,lay:'t'}]});
  confetti(80); toast('Moved to your archive'); go('gallery/a-'+r.id); };

/* ================= AFTER THE PLAN: archive, gallery, profile, subscription ================= */
const ATYPE={restaurant:'Food',activity:'Activity',tourism:'Trip',other:'Other'};
const aMembers=a=>a.members.map(id=>person(id));

/* ---------- ARCHIVE (light timeline) ---------- */
ACT.afilter=el=>{ S.afilter=el.dataset.k; rerender(); };

/* ================= shared helpers: files, photos, inputs ================= */
const INP={}; const MYN='Lina Haddad';
document.addEventListener('input',e=>{const t=e.target.closest&&e.target.closest('[data-in]'); if(t&&INP[t.dataset.in])INP[t.dataset.in](t,e)});
function pickFiles(cb,multi=true){ const i=document.createElement('input'); i.type='file'; i.accept='image/*'; i.multiple=multi; i.onchange=()=>i.files.length&&cb(i.files); i.click(); }
const loadImgs=files=>Promise.all([...files].filter(f=>f.type.startsWith('image/')).slice(0,24).map(f=>new Promise(res=>{const src=URL.createObjectURL(f),im=new Image(); im.onload=()=>res({src,ar:clamp(im.naturalWidth/im.naturalHeight,.65,1.8),name:f.name.replace(/\.[^.]+$/,'').replace(/[-_]+/g,' ').slice(0,40)}); im.onerror=()=>res(null); im.src=src;}))).then(a=>a.filter(Boolean));
function pim(p,o={}){ return p.src?`<div class="ph ${o.cls||''}" style="${o.style||''}"><img class="ok" src="${p.src}" alt="${esc(p.cap||'')}" loading="lazy"></div>`:photo(p.k,o); }
const arOf=p=>p.ar||({t:1,ls:1.5,p:.8}[p.lay]||1);
const isDark=h=>{const n=parseInt(h.slice(1),16);return ((n>>16)*.299+((n>>8)&255)*.587+(n&255)*.114)<140};

/* composer modal (used by gallery + profile) */
function composer(o){ S.cmp=o; modal(cmpHtml()); }
const cmpHtml=()=>{ const o=S.cmp,n=o.items.length; return `<div class="row sp"><h3 style="font-size:2rem">${o.title}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><p class="sm mut mt8">${n} photo${n>1?'s':''} ready. Give each a caption — you can change everything later.</p>
 <div class="cmp mt16">${o.items.map((it,i)=>`<div class="cmpi" style="--i:${i}"><div class="tb" style="--r:${[-3,2,-1,3][i%4]}deg"><div class="ph"><img class="ok" src="${it.src}" alt=""></div><button data-act="cmprm" data-i="${i}" aria-label="Remove">${icon('x')}</button></div><input class="in" data-in="cmpcap" data-i="${i}" value="${esc(it.cap)}" placeholder="Caption (optional)"></div>`).join('')}</div>
 ${o.extra?o.extra():''}<div class="row mt16"><button class="chip" data-act="cmpmore">${icon('plus')}Add more</button></div><button class="btn blk l mt16" data-act="cmpdone" ${n?'':'disabled'}>${icon('check')}${o.cta}</button>`; };
const refreshCmp=()=>{ const m=$('.modal'); if(m) m.innerHTML=cmpHtml(); };
INP.cmpcap=t=>{ S.cmp.items[+t.dataset.i].cap=t.value; }; INP.cmpshare=t=>{ S.cmp.share=t.value; };
ACT.cmprm=el=>{ S.cmp.items.splice(+el.dataset.i,1); S.cmp.items.length?refreshCmp():closeModal(); };
ACT.cmpmore=()=>pickFiles(async f=>{ (await loadImgs(f)).forEach(it=>S.cmp.items.push({...it,cap:it.name})); refreshCmp(); });
ACT.cmpdone=()=>{ const o=S.cmp; closeModal(); o.done(o.items,o.share); };

/* lightbox */
let LB=null;
function openLB(items,i,ctx={}){ closeLB(true); LB={items,i,ctx}; const d=document.createElement('div'); d.className='lb'; d.id='lb';
 d.innerHTML=`<div class="lbbg"></div><button class="chip lbx" data-act="lbclose" aria-label="Close">${icon('x')}</button><button class="lbnav prev" data-act="lbnav" data-d="-1" aria-label="Previous">${icon('back')}</button><button class="lbnav next" data-act="lbnav" data-d="1" aria-label="Next">${icon('arrow')}</button><div class="lbst"></div><div class="lbth">${items.map((p,k)=>`<button data-act="lbgo" data-i="${k}" aria-label="Photo ${k+1}">${pim(p,{w:120})}</button>`).join('')}</div>`;
 document.body.appendChild(d); document.body.style.overflow='hidden'; let x0=0;
 d.addEventListener('touchstart',e=>{x0=e.touches[0].clientX},{passive:true}); d.addEventListener('touchend',e=>{const dx=e.changedTouches[0].clientX-x0; if(Math.abs(dx)>60) ACT.lbnav({dataset:{d:dx<0?1:-1}})});
 lbShow(0); }
function lbShow(dir){ const {items,i,ctx}=LB, p=items[i], d=$('#lb'); const g=PH[p.k]||PH.hike1;
 $('.lbbg',d).style.backgroundImage=p.src?`url(${JSON.stringify(String(p.src))})`:`linear-gradient(135deg,${g[2]},${g[3]})`;
 $('.lbst',d).innerHTML=`<figure class="lbf ${dir<0?'l':dir>0?'r':''}" style="--ar:${arOf(p)};--r:${[-1.5,1.2,-.8][i%3]}deg"><div class="lbimg">${pim(p,{w:1400})}</div><input class="lbcap" data-in="lbcap" value="${esc(p.cap||'')}" placeholder="Add a caption…" maxlength="60" aria-label="Caption"></figure>
  <div class="lbmeta">${p.loc?`<span class="chip sm lil">${icon('pin')}${esc(p.loc)}</span>`:''}${p.date?`<span class="chip sm">${icon('cal')}${esc(p.date)}</span>`:''}${(p.people||[]).map(n=>`<span class="chip sm but">${esc(n)}</span>`).join('')}<button class="lbheart ${p.liked?'on':''}" data-act="lbheart" aria-label="Like">${icon('heart')}</button>${ctx.actions?ctx.actions(p):''}<span class="chip sm ink">${i+1} / ${items.length}</span></div>`;
 $$('.lbth button',d).forEach((b,k)=>{b.classList.toggle('on',k===i); if(k===i)b.scrollIntoView({inline:'center',block:'nearest'})}); }
function closeLB(silent){ const d=$('#lb'); if(!d)return; d.remove(); document.body.style.overflow=''; const c=LB&&LB.ctx; LB=null; if(!silent&&c&&c.onClose)c.onClose(); }
INP.lbcap=t=>{ LB.items[LB.i].cap=t.value; };
ACT.lbclose=()=>closeLB();
ACT.lbnav=el=>{ if(!LB)return; const d=+el.dataset.d,n=LB.items.length; LB.i=(LB.i+d+n)%n; lbShow(d); };
ACT.lbgo=el=>{ const k=+el.dataset.i; if(k===LB.i)return; const d=k>LB.i?1:-1; LB.i=k; lbShow(d); };
ACT.lbheart=el=>{ const p=LB.items[LB.i]; p.liked=!p.liked; el.classList.toggle('on',p.liked); if(p.liked){ const r=el.getBoundingClientRect(); for(let k=0;k<7;k++){ const h=document.createElement('span'); h.className='fh'; h.textContent=['❤️','💛','💙','✨'][k%4]; h.style.left=r.left+r.width/2-10+'px'; h.style.top=r.top+'px'; h.style.setProperty('--dx',(Math.random()*120-60)+'px'); h.style.animationDelay=k*70+'ms'; document.body.appendChild(h); setTimeout(()=>h.remove(),1700); } } };
document.addEventListener('click',e=>{ if(e.target.id==='lb'||(e.target.classList&&e.target.classList.contains('lbst'))) closeLB(); });
document.addEventListener('keydown',e=>{ if(!LB)return; if(e.key==='Escape')closeLB(); else if(!/INPUT|TEXTAREA/.test(document.activeElement.tagName)){ if(e.key==='ArrowRight')ACT.lbnav({dataset:{d:1}}); if(e.key==='ArrowLeft')ACT.lbnav({dataset:{d:-1}}); } });

/* ================= SHARED GALLERY STUDIO ================= */
const GT={
 scrapbook:{n:'Scrapbook',bg:'#F5EEDF',acc:'#FF6A4D',tex:'paper',frame:'pola',deco:{tape:1,pins:0,doodles:1,extras:1}},
 sunny:{n:'Sunny day',bg:'#FFE17A',acc:'#3347FF',tex:'dots',frame:'print',deco:{tape:0,pins:1,doodles:1,extras:1}},
 lilac:{n:'Lilac hour',bg:'#C9C2FF',acc:'#FF6A4D',tex:'grid',frame:'pola',deco:{tape:1,pins:0,doodles:1,extras:0}},
 midnight:{n:'Midnight',bg:'#0E1630',acc:'#FFE17A',tex:'stars',frame:'print',deco:{tape:0,pins:0,doodles:1,extras:1}},
 garden:{n:'Mint garden',bg:'#8CE7C0',acc:'#0E1630',tex:'lines',frame:'pola',deco:{tape:1,pins:1,doodles:1,extras:1}},
 cobalt:{n:'Cobalt',bg:'#3347FF',acc:'#FFE17A',tex:'dots',frame:'bare',deco:{tape:0,pins:0,doodles:1,extras:0}}
};
const GBG=['#F5EEDF','#FFE17A','#C9C2FF','#8CE7C0','#FFE3DC','#EEF1F7','#FFFFFF','#3347FF','#0E1630'], GAC=['#FF6A4D','#3347FF','#FFE17A','#8CE7C0','#C9C2FF','#0E1630','#FFFFFF'];
const GTX=[['paper','Paper'],['dots','Dots'],['grid','Grid'],['lines','Notebook'],['stars','Stars'],['none','Plain']], GFR=[['pola','Polaroid'],['print','Print'],['bare','Borderless']];
const GLAY=[['scrap','Scrapbook'],['collage','Collage'],['polaroid','Polaroids'],['wall','Photo wall']], PATR=[-4,3,-2,5,-3,4,-5,2], PATSZ=['m','s','l','s','m','s','m','l'];
const LAYSVG={scrap:'<svg viewBox="0 0 56 38"><g fill="currentColor"><rect x="3" y="6" width="16" height="20" rx="2" transform="rotate(-6 11 16)"/><rect x="21" y="12" width="16" height="20" rx="2" transform="rotate(4 29 22)" opacity=".6"/><rect x="39" y="4" width="14" height="18" rx="2" transform="rotate(-3 46 13)" opacity=".8"/></g></svg>',
 collage:'<svg viewBox="0 0 56 38"><g fill="currentColor"><rect x="2" y="2" width="24" height="22" rx="3"/><rect x="28" y="2" width="12" height="10" rx="3" opacity=".6"/><rect x="42" y="2" width="12" height="22" rx="3" opacity=".8"/><rect x="28" y="14" width="12" height="22" rx="3" opacity=".7"/><rect x="2" y="26" width="24" height="10" rx="3" opacity=".5"/><rect x="42" y="26" width="12" height="10" rx="3"/></g></svg>',
 polaroid:'<svg viewBox="0 0 56 38"><path d="M0 6h56" stroke="currentColor" stroke-width="2"/><g fill="currentColor"><rect x="4" y="9" width="14" height="22" rx="1"/><rect x="21" y="9" width="14" height="22" rx="1" opacity=".6"/><rect x="38" y="9" width="14" height="22" rx="1" opacity=".8"/></g></svg>',
 wall:'<svg viewBox="0 0 56 38"><g fill="currentColor"><rect x="2" y="2" width="16" height="16" rx="2"/><rect x="20" y="2" width="16" height="16" rx="2" opacity=".6"/><rect x="38" y="2" width="16" height="16" rx="2" opacity=".8"/><rect x="2" y="20" width="16" height="16" rx="2" opacity=".7"/><rect x="20" y="20" width="34" height="16" rx="2" opacity=".5"/></g></svg>'};
const GDEC='<svg style="left:3%;top:22%;width:64px" viewBox="0 0 24 24" fill="currentColor"><path d="M12 2l2.4 7.2H22l-6 4.6 2.3 7.2L12 16.4 5.7 21l2.3-7.2-6-4.6h7.6z"/></svg><svg style="right:4%;top:34%;width:78px;--i:1" viewBox="0 0 60 30" fill="none" stroke="currentColor" stroke-width="4" stroke-linecap="round"><path d="M3 20c8-18 14 14 22-4s14 14 22-4 6 6 10-2"/></svg><svg style="left:46%;top:13%;width:90px;--i:2" viewBox="0 0 90 60" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round"><path d="M4 50C26 10 56 6 82 24M82 24l-16-2M82 24l-6 15"/></svg><svg style="left:7%;bottom:12%;width:54px;--i:3" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/></svg><svg style="right:8%;bottom:10%;width:60px;--i:4" viewBox="0 0 24 24" fill="currentColor"><circle cx="12" cy="12" r="5"/></svg>';
const gtheme=k=>{const t=GT[k];return{bg:t.bg,acc:t.acc,tex:t.tex,frame:t.frame,deco:{...t.deco}}};
const gcfg=a=>a.cfg||(a.cfg={theme:'scrapbook',layout:'scrap',...gtheme('scrapbook')});
const gA=()=>arch(S.ga), gP=a=>a.photos.find(x=>x.id===S.gsel);
function gApply(a){ const c=gcfg(a), pg=$('#gpage'), w=$('#gwall'); if(!pg)return;
 pg.style.setProperty('--gb',c.bg); pg.style.setProperty('--gi',isDark(c.bg)?'#fff':'#0E1630'); pg.style.setProperty('--ga',c.acc);
 pg.className=pg.className.replace(/\b(tx|d)-\S+/g,'').replace(/\s+/g,' ').trim()+' tx-'+c.tex+Object.keys(c.deco).filter(k=>c.deco[k]).map(k=>' d-'+k).join('');
 w.className='gwall L-'+c.layout+' fr-'+(c.layout==='polaroid'?'pola':c.layout==='collage'?'bare':c.frame)+(w.classList.contains('anim')?' anim':''); }
function gItems(a){ const f=S.gfilter||'all', out=[]; const ps=a.photos.filter(p=>f==='all'||(p.people||[]).includes(f));
 ps.forEach((p,i)=>{ const idx=a.photos.indexOf(p); p.id=p.id||'g'+idx+Date.now();
  out.push(`<figure class="gi sz-${p.sz||PATSZ[idx%8]} look-${p.look||'none'} ${S.gsel===p.id?'sel':''}" data-id="${p.id}" data-act="gtile" draggable="true" style="--r:${p.rot??PATR[idx%8]}deg;--ar:${arOf(p)};--n:${i}"><div class="gimg">${pim(p,{w:800})}</div><figcaption class="gcap">${esc(p.cap)}</figcaption><span class="tape" style="--r:${idx%2?5:-6}deg"></span><span class="pin"></span><button class="gxp" data-act="gexp" aria-label="Open photo">${icon('eye')}</button>${(p.people||[]).length?`<div class="ptag">${p.people.slice(0,3).map(n=>`<span>${esc(n.split(' ')[0])}</span>`).join('')}</div>`:''}</figure>`);
  if(i===1) out.push(`<div class="gx sticky ${['','mint','lil','coral'][a.id.length%4]}" style="--r:-4deg;--n:${i}"><span class="tape" style="left:calc(50% - 39px);top:-12px"></span><span class="sn">“${esc(a.note)}”</span></div>`);
  if(i===3) out.push(`<div class="gx tkt" style="--r:3deg;--n:${i}"><div class="row sp"><span class="cap" style="opacity:.8;font-size:10px">Admit all friends</span>${icon('ticket')}</div><b class="d" style="font-size:1.5rem;display:block;margin-top:6px;line-height:1">${esc(a.place)}</b><div class="xs" style="opacity:.85;margin-top:6px">${esc(a.date)} · ${esc(a.location)}</div></div>`); });
 return out.join('')||`<div class="gempty" data-act="gadd">${icon('upload')}<h3 style="margin-top:10px">${f==='all'?'Add your first photos':'No photos with them yet'}</h3><p class="mt8">${f==='all'?'Tap here or drop pictures anywhere on the page.':'Tag people when you add memories.'}</p></div>`; }
function flip(fn){ const w=$('#gwall'),m=new Map(); $$('.gi',w).forEach(e=>m.set(e.dataset.id,e.getBoundingClientRect())); fn(); $$('.gi',w).forEach(e=>{ const o=m.get(e.dataset.id); if(!o)return; const n=e.getBoundingClientRect(),dx=o.left-n.left,dy=o.top-n.top; if(Math.abs(dx)+Math.abs(dy)>2) e.animate([{translate:`${dx}px ${dy}px`},{translate:'0 0'}],{duration:650,easing:'cubic-bezier(.2,.8,.2,1)'}); }); }
function gRefresh(a,mode){ const w=$('#gwall'); if(!w)return; const go=()=>{ w.innerHTML=gItems(a); gApply(a); };
 if(mode==='anim'){ w.classList.add('anim'); go(); setTimeout(()=>w.classList.remove('anim'),1800); } else if(mode==='flip') flip(go); else go(); }
const gDock=()=>{ const t=S.gtab, B=(k,ic,l,x='')=>`<button class="${t===k?'on':''}" data-act="gtab" data-k="${k}" ${x}>${icon(ic)}<span>${l}</span></button>`;
 return `${S.ghint?'':'<div class="hint">make it yours ↓</div>'}${B('theme','spark','Theme')}${B('layout','grid','Layout')}${B('style','sun','Style')}${B('extras','star','Extras')}${B('photo','camera','Photo',S.gsel?'':'disabled')}<button class="add" data-act="gadd">${icon('upload')}<span>Add</span></button><button data-act="gmode" data-m="pv">${icon('eye')}<span>Preview</span></button>`; };
function gPanel(a){ const c=gcfg(a), t=S.gtab; if(!t) return '';
 const sw=(l,k)=>`<div class="gsrow"><span>${l}</span><button class="sw ${c.deco[k]?'on':''}" data-act="gdeco" data-k="${k}" aria-label="${l}"></button></div>`;
 const chips=(list,cur,act,dis)=>`<div class="row g8 w" style="${dis?'opacity:.4;pointer-events:none':''}">${list.map(([k,l])=>`<button class="chip pk ${cur===k?'on':''}" data-act="${act}" data-k="${k}">${l}</button>`).join('')}</div>`;
 if(t==='theme') return `<h5>Pick a vibe</h5><div class="gths">${Object.entries(GT).map(([k,x])=>`<button class="gth ${c.theme===k?'on':''}" data-act="gtheme" data-k="${k}" style="background:${x.bg};color:${isDark(x.bg)?'#fff':'#0E1630'}"><i style="background:${x.acc}"></i>${x.n}</button>`).join('')}</div><p class="xs mut mt16">Themes set colors, texture, frames and decorations in one go. Fine-tune under Style and Extras.</p>`;
 if(t==='layout') return `<h5>How should it hang?</h5><div class="glays">${GLAY.map(([k,l])=>`<button class="glay ${c.layout===k?'on':''}" data-act="glay" data-k="${k}">${LAYSVG[k]}${l}</button>`).join('')}</div><p class="xs mut mt16">Drag photos to reorder them, or select one and use the arrows under Photo.</p>`;
 if(t==='style') return `<h5>Background</h5><div class="swts">${GBG.map(h=>`<button class="swt ${c.bg.toLowerCase()===h.toLowerCase()?'on':''}" data-act="gbg" data-c="${h}" style="background:${h}" aria-label="Background ${h}"></button>`).join('')}<label class="swt" style="background:conic-gradient(#FF6A4D,#FFE17A,#8CE7C0,#3347FF,#C9C2FF,#FF6A4D);position:relative;overflow:hidden"><input type="color" data-in="gbgc" value="${c.bg}" style="opacity:0;position:absolute;inset:0;width:100%;height:100%;cursor:pointer" aria-label="Custom background"></label></div>
  <h5>Accent</h5><div class="swts">${GAC.map(h=>`<button class="swt ${c.acc.toLowerCase()===h.toLowerCase()?'on':''}" data-act="gacc" data-c="${h}" style="background:${h}" aria-label="Accent ${h}"></button>`).join('')}<label class="swt" style="background:conic-gradient(#FF6A4D,#FFE17A,#8CE7C0,#3347FF,#C9C2FF,#FF6A4D);position:relative;overflow:hidden"><input type="color" data-in="gaccc" value="${c.acc}" style="opacity:0;position:absolute;inset:0;width:100%;height:100%;cursor:pointer" aria-label="Custom accent"></label></div>
  <h5>Texture</h5>${chips(GTX,c.tex,'gtex')}<h5>Frames ${['polaroid','collage'].includes(c.layout)?'<span style="text-transform:none;letter-spacing:0">· set by layout</span>':''}</h5>${chips(GFR,c.frame,'gframe',['polaroid','collage'].includes(c.layout))}`;
 if(t==='extras') return `<h5>Decorations</h5>${sw('Washi tape','tape')}${sw('Push pins','pins')}${sw('Floating doodles','doodles')}${sw('Sticky note & ticket stub','extras')}<label class="field mt16"><span>Gallery title</span><input class="in" data-in="gtitle" value="${esc(a.name)}" maxlength="40"></label><label class="field" style="margin:0"><span>Sticky note</span><input class="in" data-in="gnote" value="${esc(a.note)}" maxlength="70"></label>`;
 const p=gP(a); if(!p) return `<p class="mut">Tap a photo in the gallery to edit it.</p>`; const idx=a.photos.indexOf(p), rot=p.rot??PATR[idx%8];
 return `<div class="gins"><div>${pim(p,{w:300})}<div class="row g8 mt8"><button class="chip sm" data-act="gmove" data-d="-1" aria-label="Move earlier">${icon('back')}</button><button class="chip sm" data-act="gmove" data-d="1" aria-label="Move later">${icon('arrow')}</button></div></div><div><label class="field" style="margin-bottom:10px"><span>Caption</span><input class="in" data-in="gcap" value="${esc(p.cap)}" maxlength="60"></label><label class="field" style="margin-bottom:0"><span>Where</span><input class="in" data-in="gloc" value="${esc(p.loc||'')}"></label></div></div>
  <h5>Tilt · ${rot}°</h5><input type="range" class="rg" min="-14" max="14" value="${rot}" data-in="grot" aria-label="Tilt">
  <h5>Size</h5>${chips([['s','Small'],['m','Medium'],['l','Large']],p.sz||PATSZ[idx%8],'gsz')}<h5>Look</h5>${chips([['none','Natural'],['warm','Warm'],['fade','Faded'],['bw','Black & white'],['pop','Pop']],p.look||'none','glook')}
  <div class="row g8 mt24"><button class="btn s w" data-act="gexp">${icon('eye')}Open</button><button class="btn s ghost" data-act="gdel">${icon('trash')}Remove</button></div>`; }
function gUI(a){ const d=$('#gdock'),w=$('#gpanelw'); if(!d)return; d.innerHTML=gDock(); const old=$('.gpanel',w), sc=old?old.scrollTop:0; const h=gPanel(a); w.innerHTML=h?`<div class="gpanel">${h}</div>`:''; const n=$('.gpanel',w); if(n&&old)n.scrollTop=sc; }
ACT.gmode=el=>{ const pv=el.dataset.m==='pv', pg=$('#gpage'); pg.classList.toggle('pv',pv); $$('.gtog button').forEach(b=>b.classList.toggle('on',(b.dataset.m==='pv')===pv)); if(pv){ S.gsel=null; $$('.gi.sel').forEach(x=>x.classList.remove('sel')); window.scrollTo({top:0,behavior:'smooth'}); toast('Previewing — this is how friends see it','eye'); } };
ACT.gtab=el=>{ S.ghint=1; S.gtab=S.gtab===el.dataset.k?null:el.dataset.k; gUI(gA()); };
ACT.gtheme=el=>{ const a=gA(),c=gcfg(a); c.theme=el.dataset.k; Object.assign(c,gtheme(c.theme)); gApply(a); gUI(a); };
ACT.glay=el=>{ const a=gA(); gcfg(a).layout=el.dataset.k; gRefresh(a,'flip'); gUI(a); };
ACT.gbg=el=>{ const a=gA(); gcfg(a).bg=el.dataset.c; gApply(a); gUI(a); };
ACT.gacc=el=>{ const a=gA(); gcfg(a).acc=el.dataset.c; gApply(a); gUI(a); };
ACT.gtex=el=>{ const a=gA(); gcfg(a).tex=el.dataset.k; gApply(a); gUI(a); };
ACT.gframe=el=>{ const a=gA(); gcfg(a).frame=el.dataset.k; gApply(a); gUI(a); };
ACT.gdeco=el=>{ const a=gA(),c=gcfg(a),k=el.dataset.k; c.deco[k]=c.deco[k]?0:1; el.classList.toggle('on',!!c.deco[k]); gApply(a); };
INP.gbgc=t=>{ const a=gA(); gcfg(a).bg=t.value; gApply(a); }; INP.gaccc=t=>{ const a=gA(); gcfg(a).acc=t.value; gApply(a); };
INP.gtitle=t=>{ gA().name=t.value; $('#gtitle').textContent=t.value||'Untitled'; };
INP.gnote=t=>{ const a=gA(); a.note=t.value; $$('.gx .sn').forEach(x=>x.textContent='“'+t.value+'”'); };
INP.gcap=t=>{ const p=gP(gA()); p.cap=t.value; const e=$(`.gi[data-id="${p.id}"] .gcap`); if(e)e.textContent=t.value; };
INP.gloc=t=>{ gP(gA()).loc=t.value; };
INP.grot=t=>{ const p=gP(gA()); p.rot=+t.value; const e=$(`.gi[data-id="${p.id}"]`); e&&e.style.setProperty('--r',t.value+'deg'); if(t.previousElementSibling)t.previousElementSibling.textContent='Tilt · '+t.value+'°'; };
const gLB=(a,id)=>{ const f=S.gfilter||'all', list=a.photos.filter(p=>f==='all'||(p.people||[]).includes(f)); openLB(list,Math.max(0,list.findIndex(p=>p.id===id)),{onClose:()=>gRefresh(a)}); };
ACT.gtile=el=>{ const a=gA(), pg=$('#gpage'); if(pg.classList.contains('pv')) return gLB(a,el.dataset.id);
 S.gsel=el.dataset.id; S.gtab='photo'; S.ghint=1; $$('.gi').forEach(x=>x.classList.toggle('sel',x===el)); gUI(a); };
ACT.gexp=el=>{ const a=gA(), g=el.closest&&el.closest('.gi'); gLB(a,g?g.dataset.id:S.gsel); };
ACT.gmove=el=>{ const a=gA(), i=a.photos.findIndex(x=>x.id===S.gsel), j=clamp(i+(+el.dataset.d),0,a.photos.length-1); if(i<0||i===j)return; const [m]=a.photos.splice(i,1); a.photos.splice(j,0,m); gRefresh(a,'flip'); };
ACT.gsz=el=>{ const a=gA(); gP(a).sz=el.dataset.k; gRefresh(a,'flip'); gUI(a); };
ACT.glook=el=>{ const a=gA(); gP(a).look=el.dataset.k; gRefresh(a); gUI(a); };
ACT.gdel=()=>{ const a=gA(), i=a.photos.findIndex(x=>x.id===S.gsel); if(i<0)return; a.photos.splice(i,1); S.gsel=null; S.gtab=null; gRefresh(a,'flip'); gUI(a); toast('Photo removed','trash'); };
ACT.gfilter=el=>{ S.gfilter=el.dataset.k; $$('[data-act="gfilter"]').forEach(b=>b.classList.toggle('on',b===el)); gRefresh(gA(),'anim'); };
ACT.gshare=()=>{ try{navigator.clipboard&&navigator.clipboard.writeText(location.href)}catch(e){} toast('Link copied — friends see this exact design','link'); };
const gAddFiles=async files=>{ const a=gA(), items=await loadImgs(files); if(!items.length) return toast('Choose image files (JPG, PNG, WebP)','camera');
 composer({title:'Add to the scrapbook',cta:'Add to gallery',items:items.map(it=>({...it,cap:it.name})),done:its=>{ its.forEach((it,i)=>a.photos.push({id:'u'+Date.now()+i,src:it.src,ar:it.ar,cap:it.cap||'New memory',people:[],loc:a.location})); S.gfilter='all'; $$('[data-act="gfilter"]').forEach(b=>b.classList.toggle('on',b.dataset.k==='all')); gRefresh(a,'anim'); toast(its.length+' photo'+(its.length>1?'s':'')+' added','camera'); setTimeout(()=>$('#gwall .gi:last-of-type')&&$('#gwall .gi:last-of-type').scrollIntoView({behavior:'smooth',block:'center'}),400); }}); };
ACT.gadd=()=>pickFiles(gAddFiles); ACT.addmem=el=>{ S.ga=el.dataset.a||S.ga; pickFiles(gAddFiles); };
/* drag: reorder photos + drop files */
document.addEventListener('dragstart',e=>{ const g=e.target.closest&&e.target.closest('.gi[data-id]'); if(!g)return; if($('#gpage.pv')){e.preventDefault();return;} S.gdrag=g.dataset.id; g.classList.add('drag'); e.dataTransfer.effectAllowed='move'; try{e.dataTransfer.setData('text/plain',g.dataset.id)}catch(_){} });
document.addEventListener('dragover',e=>{ const pg=$('#gpage'),pp=$('#pprof'); if(!pg&&!pp)return; if([...(e.dataTransfer?.types||[])].includes('Files')){ e.preventDefault(); pg&&pg.classList.add('dropping'); return; } const g=e.target.closest&&e.target.closest('.gi[data-id]'); if(g&&S.gdrag){ e.preventDefault(); $$('.gi.over').forEach(x=>x.classList.remove('over')); if(g.dataset.id!==S.gdrag)g.classList.add('over'); } });
document.addEventListener('dragleave',e=>{ if(!e.relatedTarget){ const pg=$('#gpage'); pg&&pg.classList.remove('dropping'); } });
document.addEventListener('dragend',()=>{ S.gdrag=null; $$('.gi.drag,.gi.over').forEach(x=>x.classList.remove('drag','over')); });
document.addEventListener('drop',e=>{ const pg=$('#gpage'),pp=$('#pprof'); pg&&pg.classList.remove('dropping'); const fl=e.dataTransfer&&e.dataTransfer.files;
 if(fl&&fl.length&&(pg||pp)){ e.preventDefault(); (pg?gAddFiles:pAddFiles)(fl); return; }
 const g=e.target.closest&&e.target.closest('.gi[data-id]'); if(!g||!S.gdrag)return; e.preventDefault(); const a=gA(), from=a.photos.findIndex(x=>x.id===S.gdrag), to=a.photos.findIndex(x=>x.id===g.dataset.id); S.gdrag=null; if(from<0||to<0||from===to)return; const [m]=a.photos.splice(from,1); a.photos.splice(to,0,m); gRefresh(a,'flip'); });

/* ================= PROFILE ================= */
S.me.tags=['Levantine food','Sunsets','History','Quiet terraces','Day trips','Board games','Up to 20 JD']; S.me.avatar=null; S.ptab='posts';
S.posts=[['lanterns','Golden hour hoarder','Rainbow Street','3 Oct',24],['sunset','Chasing the last light','Umm Qais','28 Sep',41],['mezze','Dips. So many dips.','Downtown','11 Jul',18],['hike2','Climb to the sunset rock','Wadi Rum','18 Apr',63],['friends1','The usual suspects','Amman','2 May',35],['picnic','Lunch in the shade','Ajloun','23 Aug',29],['castle','Every. Single. Tower.','Ajloun Castle','23 Aug',52]].map((x,i)=>({id:'sp'+i,k:x[0],cap:x[1],loc:x[2],date:x[3],likes:x[4],people:[]}));
const taggedPhotos=()=>ARCHIVE.flatMap(a=>a.photos.filter(p=>(p.people||[]).includes(MYN)&&p.by!=='me').map(p=>({...p,date:a.date,g:a})));
function postToGallery(p,a){ if(a.photos.some(x=>x.from===p.id)) return false; a.photos.push({id:'s'+p.id+Date.now(),from:p.id,src:p.src,k:p.k,ar:p.ar,cap:p.cap,loc:p.loc||a.location,people:[MYN],by:'me',lay:'t'}); p.gather=a.id; return true; }
function profPosts(){ const ps=S.posts; return `<div class="pgrid"><button class="pt up" data-act="pnew">${icon('upload')}<div>Add photos<div class="xs" style="font-weight:500">tap, or drop files here</div></div></button>${ps.map((p,i)=>`<figure class="pt ${ps.length>3&&i%9===0?'big':''} ${p.fresh?'fresh':''}" data-act="popen" data-i="${i}">${pim(p,{cls:'zoom',w:700})}${p.gather?`<span class="chip sm but gtag">${icon('ticket')}${esc(arch(p.gather).name)}</span>`:''}<figcaption class="ov2"><div class="hand">${esc(p.cap)}</div><span>${icon('heart')}${p.likes+(p.liked?1:0)}<i style="font-style:normal;opacity:.7;margin-left:6px">${esc(p.loc||'')}</i></span></figcaption></figure>`).join('')}</div>`; }
function profGathers(){ return `<div class="gcards">${ARCHIVE.map((a,i)=>{ const mine=S.posts.filter(p=>p.gather===a.id).length, tg=a.photos.filter(p=>(p.people||[]).includes(MYN)&&p.by!=='me').length;
 return `<div class="card gc1 rv z" style="--i:${i%2}"><a class="hd" href="#/gallery/${a.id}" style="display:block">${photo(a.ph,{cls:'zoom',w:800})}<span class="chip sm but" style="position:absolute;left:14px;top:14px;z-index:4">${icon('pin')}${esc(a.location)}</span></a><div class="bd"><div class="row sp"><h3 style="font-size:1.6rem">${esc(a.name)}</h3><span class="sm mut">${a.date}</span></div><p class="hand mt8" style="font-size:1.5rem;color:var(--cob-d)">“${esc(a.note)}”</p>
  <div class="row sp mt16">${avstack(aMembers(a),'sm')}<div class="memstrip" style="margin:0">${a.photos.slice(0,4).map((p,k)=>`<div class="m" style="--r:${[-6,4,-3,6][k]}deg">${pim(p,{w:160})}</div>`).join('')}</div></div>
  <div class="thread"><i></i><span>${mine} of your posts · ${tg} tagged</span><b class="chip sm ink">${a.photos.length} in gallery</b></div>
  <div class="row g8 mt16 w"><a class="btn s" href="#/gallery/${a.id}">${icon('camera')}Open gallery</a><button class="btn s w" data-act="pshare" data-a="${a.id}">${icon('upload')}Add my photos</button></div></div></div>`; }).join('')}</div>`; }
function profTagged(){ const t=taggedPhotos(); return `<p class="hand" style="font-size:2rem;color:var(--cob-d);margin-bottom:16px">photos your friends tagged you in</p><div class="pgrid">${t.map((p,i)=>`<figure class="pt" data-act="ptag" data-i="${i}">${pim(p,{cls:'zoom',w:600})}<span class="chip sm but gtag">${icon('ticket')}${esc(p.g.name)}</span><figcaption class="ov2"><div class="hand">${esc(p.cap)}</div></figcaption></figure>`).join('')||'<p class="mut">Nothing yet.</p>'}</div>`; }
function profSettings(){ return `<div class="grid g2" style="gap:24px;align-items:start"><div class="col" style="gap:24px"><div class="card"><div class="row sp"><h3>Saved places</h3><span class="sm mut">${S.savedPlaces.length} saved</span></div><div class="grid g4 mt16" style="gap:12px">${S.savedPlaces.map(k=>`<div style="border-radius:20px;overflow:hidden;aspect-ratio:1;position:relative">${photo(k,{cls:'zoom',w:300,style:'position:absolute;inset:0'})}</div>`).join('')}</div></div>
  <a class="card but row sp" href="#/subscription" style="text-decoration:none;rotate:-1deg"><div class="row g16">${icon('gift')}<div><b class="d" style="font-size:1.3rem;display:block">${S.tries.left} free ${S.tries.left===1?'try':'tries'} left</b><span class="sm">Subscription details</span></div></div>${icon('arrow')}</a></div>
  <div class="card"><h3>Settings</h3><div class="mt16">${[['Push notifications',1],['Email me when it’s my turn',1],['Show me in friends’ suggestions',0]].map(([l,on])=>`<div class="setrow"><span>${l}</span><button class="sw ${on?'on':''}" data-act="tog" aria-label="${l}"></button></div>`).join('')}<div class="setrow"><span>Email</span><span class="mut">${esc(S.me.email)}</span></div><div class="setrow"><span>Password</span><a class="link sm" href="#/forgot">Change</a></div><div class="setrow"><span>Log out</span><a class="btn s ghost" href="#/login">Log out</a></div></div></div></div>`; }
const profTab=t=>({posts:profPosts,gathers:profGathers,tagged:profTagged,settings:profSettings}[t]||profPosts)();
ACT.ptab=el=>{ S.ptab=el.dataset.k; $$('.ptab').forEach(b=>b.classList.toggle('on',b===el)); $('#ptab').innerHTML=profTab(S.ptab); $$('#ptab .rv').forEach(x=>IO&&IO.observe(x)); };
ACT.tog=el=>el.classList.toggle('on');
const pAddFiles=async files=>{ const items=await loadImgs(files); if(!items.length) return toast('Choose image files (JPG, PNG, WebP)','camera');
 composer({title:items.length>1?'New posts':'New post',cta:'Post to my profile',items:items.map(it=>({...it,cap:it.name})),
  extra:()=>`<label class="field mt16" style="margin-bottom:0"><span>Also share to a Gather gallery</span><select class="in" data-in="cmpshare"><option value="">Just my profile</option>${ARCHIVE.map(a=>`<option value="${a.id}" ${S.cmp.share===a.id?'selected':''}>${esc(a.name)}</option>`).join('')}</select></label>`,
  done:(its,share)=>{ const a=share&&arch(share); const ps=its.map((it,i)=>({id:'u'+Date.now()+i,src:it.src,ar:it.ar,cap:it.cap||'New post',loc:S.me.city,date:'Today',likes:0,people:[],fresh:true})); S.posts.unshift(...ps); if(a) ps.forEach(p=>postToGallery(p,a)); S.ptab='posts'; rerender(); setTimeout(()=>ps.forEach(p=>delete p.fresh),1500); toast(a?`Posted · also in “${a.name}”`:'Posted to your profile','camera'); }}); };
ACT.pnew=()=>pickFiles(pAddFiles);
ACT.pavatar=()=>pickFiles(f=>{ S.me.avatar=URL.createObjectURL(f[0]); toast('Profile picture updated','camera'); rerender(); },false);
ACT.popen=el=>openLB(S.posts,+el.dataset.i,{actions:p=>`<button class="chip sm" data-act="lbshare">${icon('ticket')}Share to a Gather</button><button class="chip sm coral" data-act="lbdel" aria-label="Delete post">${icon('trash')}</button>`,onClose:()=>rerender()});
ACT.ptag=el=>openLB(taggedPhotos(),+el.dataset.i,{});
ACT.lbdel=()=>{ const {items,i,ctx}=LB; items.splice(i,1); if(!items.length){ closeLB(); return; } openLB(items,Math.min(i,items.length-1),ctx); toast('Post deleted','trash'); };
const shareHtml=()=>{ const s=S.psh, single=!!s.post; return `<div class="row sp"><h3 style="font-size:1.8rem">${single?'Share to a Gather':'Add to '+esc(arch(s.a).name)}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div>
 ${single?`<p class="sm mut mt8">Pick the gallery this photo should join.</p><div class="col mt16" style="gap:10px">${ARCHIVE.map(a=>`<button class="contact" data-act="pshto" data-a="${a.id}" style="text-align:left"><div style="width:54px;height:54px;border-radius:14px;overflow:hidden;position:relative;flex:none">${photo(a.ph,{w:120,style:'position:absolute;inset:0'})}</div><div><b>${esc(a.name)}</b><div class="xs mut">${a.date} · ${a.photos.length} photos</div></div></button>`).join('')}</div>`
 :`<p class="sm mut mt8">Pick from your posts — they join the shared gallery with your name on them.</p><div class="thumbs mt16" style="max-height:40vh;overflow:auto;padding:4px">${S.posts.map(p=>`<button class="${s.sel.includes(p.id)?'on':''}" data-act="pshpick" data-id="${p.id}">${pim(p,{w:200})}</button>`).join('')}</div><button class="btn blk l mt16" data-act="pshgo" ${s.sel.length?'':'disabled'}>${icon('check')}Add ${s.sel.length||''} to gallery</button>`}`; };
const refreshSh=()=>{ const m=$('.modal'); if(m)m.innerHTML=shareHtml(); };
ACT.pshare=el=>{ S.psh={a:el.dataset.a,sel:[]}; modal(shareHtml()); };
ACT.pshpick=el=>{ const s=S.psh.sel,i=s.indexOf(el.dataset.id); i>=0?s.splice(i,1):s.push(el.dataset.id); refreshSh(); };
ACT.pshgo=()=>{ const a=arch(S.psh.a); let n=0; S.psh.sel.forEach(id=>{ const p=S.posts.find(x=>x.id===id); if(p&&postToGallery(p,a))n++; }); closeModal(); toast(n?`${n} added to “${a.name}”`:'Already in that gallery','camera'); rerender(); };
ACT.lbshare=()=>{ const p=LB.items[LB.i]; closeLB(true); S.psh={post:p}; modal(shareHtml()); };
ACT.pshto=el=>{ const a=arch(el.dataset.a), ok=postToGallery(S.psh.post,a); closeModal(); toast(ok?`Shared to “${a.name}”`:'Already in that gallery','ticket'); rerender(); };
ACT.editprof=()=>modal(`<div class="row sp"><h3 style="font-size:2rem">Edit profile</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div>
 <div class="row g16 mt16">${av(P.me,'lg')}<button class="btn s w" data-act="pavatar">${icon('camera')}Change photo</button></div>
 <label class="field mt16"><span>Name</span><input class="in" id="epn" value="${esc(S.me.name)}"></label><div class="grid g2" style="gap:12px"><label class="field"><span>Username</span><input class="in" id="epu" value="${esc(S.me.user)}"></label><label class="field"><span>City</span><input class="in" id="epc" value="${esc(S.me.city)}"></label></div>
 <label class="field"><span>Bio</span><textarea class="in" id="epb" maxlength="160">${esc(S.me.bio)}</textarea></label><label class="field"><span>Interests <small class="mut">(comma separated)</small></span><input class="in" id="epi" value="${esc(S.me.tags.join(', '))}"></label><button class="btn blk l" data-act="saveprof">${icon('check')}Save changes</button>`);
ACT.saveprof=()=>{ const g=id=>$('#'+id).value.trim(); S.me.name=g('epn')||S.me.name; P.me.name=S.me.name; S.me.user=g('epu')||S.me.user; S.me.city=g('epc')||S.me.city; S.me.bio=g('epb'); S.me.tags=g('epi').split(',').map(x=>x.trim()).filter(Boolean).slice(0,10); closeModal(); toast('Profile updated'); rerender(); };

/* ---------- SUBSCRIPTION ---------- */
/* ================= ADMIN ================= */
let USERS=[
 {id:1,n:'Lina Haddad',e:'lina@example.com',c:0,j:'Aug 2026',g:6,s:'Active'},{id:2,n:'Omar Khalil',e:'omar@example.com',c:1,j:'Aug 2026',g:9,s:'Active'},{id:3,n:'Rana Saeed',e:'rana@example.com',c:4,j:'Aug 2026',g:7,s:'Active'},
 {id:4,n:'Yousef Amin',e:'yousef@example.com',c:2,j:'Sep 2026',g:4,s:'Active'},{id:5,n:'Dana Fares',e:'dana@example.com',c:3,j:'Sep 2026',g:8,s:'Active'},{id:6,n:'Tarek Nabil',e:'tarek@example.com',c:5,j:'Sep 2026',g:3,s:'Unverified'},
 {id:7,n:'Mariam Odeh',e:'mariam@example.com',c:1,j:'Jul 2026',g:12,s:'Active'},{id:8,n:'Sara Nimri',e:'sara@example.com',c:3,j:'Jul 2026',g:5,s:'Active'},{id:9,n:'Yasmeen Tahboub',e:'yasmeen@example.com',c:4,j:'Oct 2026',g:1,s:'Active'},{id:10,n:'Karim Z.',e:'karim.z@example.com',c:2,j:'Oct 2026',g:0,s:'Suspended'}];
let REPORTS=[
 {id:1,t:'Place',w:'Dice & Co. Board-Game Café',why:'Opening hours look outdated',by:'Dana Fares',sev:'Low',st:'Open'},
 {id:2,t:'User',w:'Karim Z.',why:'Spam invitations to many rooms',by:'Omar Khalil',sev:'High',st:'Open'},
 {id:3,t:'Photo',w:'Gallery · Strike Night',why:'Photo uploaded without permission',by:'Tarek Nabil',sev:'Medium',st:'Open'},
 {id:4,t:'Place',w:'Hashem Restaurant',why:'Price range incorrect',by:'Rana Saeed',sev:'Low',st:'Resolved'}];
let APLACES=PLACES.map(p=>({...p}));
const ADMIN_NAV=[['','Dashboard','grid'],['users','Users','users'],['rooms','Rooms','home'],['places','Places','pin'],['reports','Reports','flag'],['partners','Partners','market'],['stats','Statistics','chart'],['settings','Settings','gear']];
const sevCls={Low:'mint',Medium:'but',High:'coral'};
function admShell(tab,title,sub,inner,action=''){
  return `<div class="adm"><aside><a class="brand" href="#/admin" style="color:#fff;padding:6px 8px;margin-bottom:18px;font-size:24px"><span class="mark"><i></i><i></i><i></i></span>Gather<span class="chip sm but" style="margin-left:6px;color:var(--ink)">admin</span></a>
   ${ADMIN_NAV.map(([k,l,ic])=>`<a href="#/admin${k?'/'+k:''}" class="${tab===k?'on':''}">${icon(ic)}<span>${l}</span></a>`).join('')}<div style="flex:1"></div><a href="#/dashboard">${icon('back')}<span>Exit admin</span></a></aside>
   <main><div class="row sp w g24" style="margin-bottom:26px"><div><h1>${title}</h1><p class="mut mt8">${sub}</p></div>${action}</div>${inner}</main></div>`;
}
V.admin=(tab='')=>{
  const T={'':adminDash,users:adminUsers,rooms:adminRooms,places:adminPlaces,reports:adminReports,stats:adminStats,settings:adminSettings}[tab]||adminDash;
  return T(tab);
};
const kpi=(l,n,d,c)=>`<div class="kpi rv z"><span class="cap mut">${l}</span><b data-count="${n}">0</b><span class="sm" style="color:${c||'var(--mint-d)'};font-weight:700">${d}</span></div>`;
/* Each standalone admin page supplies its own view below these placeholders. */
function adminDash() { return ''; }
function adminUsers() { return ''; }
function adminRooms() { return ''; }
function adminPlaces() { return ''; }
function adminReports() { return ''; }
function adminStats() { return ''; }
function adminSettings() { return ''; }

window.addEventListener('error',e=>console.error('GATHER ERR',e.message,e.filename,e.lineno));
