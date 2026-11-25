const fs=require("fs");
const [zonesF,ipF,samplesF,out]=process.argv.slice(2);
const zones=JSON.parse(fs.readFileSync(zonesF,"utf8"));
const ip=JSON.parse(fs.readFileSync(ipF,"utf8"));
let R=fs.readFileSync(samplesF,"utf8").trim().split("\n").slice(1).map(l=>l.split(","));
// drop trailing reset samples (exact start pose after movement)
while(R.length>1&&R[R.length-1][2]=="35.240"&&R[R.length-1][4]=="35.000")R.pop();
const xs=zones.flatMap(z=>[z.min.x,z.max.x]),zs=zones.flatMap(z=>[z.min.z,z.max.z]);
const minX=Math.min(...xs)-2,maxX=Math.max(...xs)+2,minZ=Math.min(...zs)-2,maxZ=Math.max(...zs)+2;
const W=640,sc=W/(maxX-minX),H=Math.round((maxZ-minZ)*sc);
const X=x=>((x-minX)*sc).toFixed(1),Y=z=>((maxZ-z)*sc).toFixed(1);
const pal={Lobby:"#e8f0fb",Room1:"#fdf0e0",Room2:"#e9f6ec",Room3:"#f6ebf6",Room4:"#fbf6dd",Center:"#eef0f3",Curve:"#e6f4f5"};
let s=`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${W} ${H}" width="100%" style="max-width:${W}px;font-family:Segoe UI,Arial,sans-serif">`;
s+=`<rect x="0" y="0" width="${W}" height="${H}" fill="#ffffff"/>`;
const order=[...zones].sort((a,b)=>(b.s.x*b.s.z)-(a.s.x*a.s.z));
for(const z of order){const id=z.n.replace("Zone_","");const fill=pal[id]||"#f3f5f8";
 s+=`<rect x="${X(z.min.x)}" y="${Y(z.max.z)}" width="${(z.s.x*sc).toFixed(1)}" height="${(z.s.z*sc).toFixed(1)}" fill="${fill}" fill-opacity="0.85" stroke="#5b7fb3" stroke-width="1.2"/>`;}
for(const z of order){const id=z.n.replace("Zone_","");const cx=(z.min.x+z.max.x)/2,cz=(z.min.z+z.max.z)/2;const small=z.s.x*sc<70||z.s.z*sc<40;
 s+=`<text x="${X(cx)}" y="${Y(cz)}" text-anchor="middle" dominant-baseline="middle" font-size="${small?9:12}" font-weight="600" fill="#33415c">${id}</text>`;}
const seen=new Set();for(const p of ip){const k=p.ex+p.x.toFixed(1);if(seen.has(k))continue;seen.add(k);s+=`<circle cx="${X(p.x)}" cy="${Y(p.z)}" r="2.6" fill="#c0392b" fill-opacity="0.75"/>`;}
const pts=R.map(r=>`${X(+r[2])},${Y(+r[4])}`).join(" ");
s+=`<polyline points="${pts}" fill="none" stroke="#1f5fa8" stroke-width="2.4" stroke-linejoin="round" stroke-linecap="round"/>`;
const a=R[0],b=R[R.length-1];
s+=`<circle cx="${X(+a[2])}" cy="${Y(+a[4])}" r="5" fill="#1e7a46" stroke="#fff" stroke-width="1.5"/><circle cx="${X(+b[2])}" cy="${Y(+b[4])}" r="5" fill="#1f5fa8" stroke="#fff" stroke-width="1.5"/>`;
// legend
const ly=H-58;s+=`<rect x="8" y="${ly}" width="232" height="50" rx="5" fill="#ffffff" fill-opacity="0.92" stroke="#d9dee7"/>`;
s+=`<line x1="18" y1="${ly+14}" x2="40" y2="${ly+14}" stroke="#1f5fa8" stroke-width="2.4"/><text x="46" y="${ly+18}" font-size="10" fill="#1d2433">Διαδρομή (δοκιμή 2δ, 102 s)</text>`;
s+=`<circle cx="24" cy="${ly+32}" r="4" fill="#1e7a46"/><text x="32" y="${ly+36}" font-size="10" fill="#1d2433">Αρχή</text><circle cx="78" cy="${ly+32}" r="4" fill="#1f5fa8"/><text x="86" y="${ly+36}" font-size="10" fill="#1d2433">Τέλος</text>`;
s+=`<circle cx="130" cy="${ly+32}" r="3" fill="#c0392b"/><text x="138" y="${ly+36}" font-size="10" fill="#1d2433">Ταμπέλα εκθέματος</text>`;
s+=`<text x="${W-8}" y="14" text-anchor="end" font-size="10" fill="#5b6475">Κάτοψη (άξονες x, z) · 10 m ≈ ${(10*sc).toFixed(0)} px</text>`;
s+=`</svg>`;
fs.writeFileSync(out,s);console.log("svg",W,"x",H,"points",R.length);
