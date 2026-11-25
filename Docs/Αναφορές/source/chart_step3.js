const fs=require("fs");
const sc=["1 Συνεχής","2 Παρατήρηση","3 Πήγαινε-έλα","4 Περιορισμένη"];
const col=["#1f5fa8","#2e9b6b","#d9822b","#8a6fb3"];
const P=[["Μέση ταχύτητα (m/s)",[0.39,0.16,1.02,0.00],2],["Χρόνος ακινησίας (s)",[16.3,24.0,0.2,25.7],1],["Αλλαγές κατεύθυνσης",[0.75,0.29,2.60,0.00],2],["Χρόνος κοντά ≤4 m (s)*",[19.4,25.2,6.8,0.0],1],
 ["Χρόνος που κοιτάει (s)*",[18.3,26.2,4.7,0.0],1],["Αλληλεπιδράσεις",[0,0.71,0,0],2],["Επιστροφές σε περιοχές",[0,0,1.28,0],2]];
const W=680,cols=4,pw=W/cols,ph=150,rows=2,H=ph*rows+10;
let s=`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${W} ${H}" width="100%" style="max-width:${W}px;font-family:Segoe UI,Arial,sans-serif">`;
P.forEach(([title,vals,dec],k)=>{const cx=(k%cols)*pw,cy=Math.floor(k/cols)*ph;const max=Math.max(...vals)||1;const top=cy+34,bot=cy+ph-14,bh=bot-top;const bw=(pw-36)/4;
 s+=`<text x="${cx+pw/2}" y="${cy+16}" text-anchor="middle" font-size="11" font-weight="600" fill="#1d2433">${title}</text>`;
 s+=`<line x1="${cx+14}" y1="${bot}" x2="${cx+pw-14}" y2="${bot}" stroke="#c9d0db"/>`;
 vals.forEach((v,i)=>{const h=v/max*(bh-12);const x=cx+18+i*bw;s+=`<rect x="${(x+3).toFixed(1)}" y="${(bot-h).toFixed(1)}" width="${(bw-6).toFixed(1)}" height="${h.toFixed(1)}" rx="2" fill="${col[i]}"/>`;
  s+=`<text x="${(x+bw/2).toFixed(1)}" y="${(bot-h-3).toFixed(1)}" text-anchor="middle" font-size="9.5" fill="#1d2433">${v.toFixed(dec).replace(".",",")}</text>`;});});
const lx=(7%cols)*pw+14,ly=ph+30;sc.forEach((n,i)=>{s+=`<rect x="${lx}" y="${ly+i*20}" width="12" height="12" rx="2" fill="${col[i]}"/><text x="${lx+18}" y="${ly+i*20+10}" font-size="10.5" fill="#1d2433">${n}</text>`});
s+=`</svg>`;fs.writeFileSync(process.argv[2],s);console.log("ok");
