const {createServer} = require('node:http');
const {readFileSync} = require('node:fs');
const {join} = require('node:path');
const page = readFileSync(join(__dirname, 'fixture.html'));
createServer((req,res) => {
  if (req.method !== 'GET' || req.url.split('?')[0] !== '/fixture.html') {
    res.writeHead(404).end();
    return;
  }
  res.writeHead(200, {'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-store'}).end(page);
}).listen(8765, '127.0.0.1', () => console.log('http://127.0.0.1:8765/fixture.html?side=A'));
