// Builds a report: replaces {{FILE:path}} (relative to the project root), {{SVG}} and
// {{NAME}} placeholders with escaped file contents / raw SVG / named text files.
// Usage: node build.js <template> <projectRoot> <out.html> [NAME=path ...]
const fs = require('fs');
const path = require('path');
const [tpl, root, out, ...extra] = process.argv.slice(2);
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
let html = fs.readFileSync(tpl, 'utf8');
html = html.replace(/\{\{FILE:([^}]+)\}\}/g, (m, p) => esc(fs.readFileSync(path.join(root, p), 'utf8').trimEnd()));
for (const kv of extra) {
  const i = kv.indexOf('=');
  const name = kv.slice(0, i), file = kv.slice(i + 1);
  const text = fs.readFileSync(file, 'utf8').trimEnd();
  html = html.split('{{' + name + '}}').join(name === 'SVG' ? text : esc(text));
}
const left = html.match(/\{\{[^}]+\}\}/g);
if (left) console.log('WARNING: unreplaced placeholders:', left);
fs.writeFileSync(out, html, 'utf8');
console.log('written', out);
