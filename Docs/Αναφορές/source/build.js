// Builds the report HTML by inserting the committed files (escaped) into the template.
const fs = require('fs');
const path = require('path');
const [tpl, jsonFile, csFile, out] = process.argv.slice(2);
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
let html = fs.readFileSync(tpl, 'utf8');
html = html.replace('{{JSON}}', esc(fs.readFileSync(jsonFile, 'utf8').trimEnd()));
html = html.replace('{{CS}}', esc(fs.readFileSync(csFile, 'utf8').trimEnd()));
fs.writeFileSync(out, html, 'utf8');
console.log('written', out);
