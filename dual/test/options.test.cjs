const {readFileSync}=require('node:fs');
const {join}=require('node:path');
const {test}=require('node:test');
const assert=require('node:assert/strict');
const vm=require('node:vm');
const path=join(__dirname,'../extension');
const option=readFileSync(join(path,'options.js'),'utf8');
const blob=readFileSync(join(path,'blob-page.js'),'utf8');
const next=()=>new Promise(setImmediate);

test('one settings UI grants native access only on Windows selection, and revokes it on return',async()=>{
  let mode, allowNative=false, clipboard='';
  const requests=[], revocations=[], opened=[], granted=new Set();
  const nodes=new Map();
  for(const id of ['#status','#allow','#remove','#mode-form','#mode-controls','#mode-status','#download-status',
      '#allow-downloads','#extension-id','#copy-extension-id','#copy-status','#shortcuts-link','#downloads-link','#settings-link-status']){
    nodes.set(id,{elements:{captureMode:{}},addEventListener(type,fn){this[type]=fn}});
  }
  const node=id=>nodes.get(id);
  const extensionId='abcdefghijklmnopabcdefghijklmnop';
  const chrome={runtime:{id:extensionId,sendMessage:async message=>{
    assert.equal(message.type,'set-capture-mode');
    mode=message.mode;
    if(mode==='standalone') {revocations.push('nativeMessaging');granted.delete('nativeMessaging');}
    return {ok:true};
  }},tabs:{create:async ({url})=>opened.push(url)},
    storage:{local:{get:async()=>({captureMode:mode}),set:async x=>{mode=x.captureMode}}},
    permissions:{
      contains:async o=>granted.has(o.permissions?.[0]),
      request:async o=>{const name=o.permissions[0];requests.push(name);
        if(name==='nativeMessaging'&&!allowNative)return false;
        granted.add(name);return true;},
      remove:async o=>{revocations.push(o.permissions[0]);return granted.delete(o.permissions[0]);}},
    scripting:{getRegisteredContentScripts:async()=>[]}};
  vm.runInNewContext(option,{chrome,document:{querySelector:node},navigator:{clipboard:{writeText:async v=>{clipboard=v}}}});
  await next();
  const form=node('#mode-form');
  assert.equal(form.elements.captureMode.value,'standalone');
  assert.deepEqual(requests,[]);
  assert.equal(node('#extension-id').value,extensionId);
  await node('#shortcuts-link').click({preventDefault(){}});
  await node('#downloads-link').click({preventDefault(){}});
  assert.deepEqual(opened,['chrome://extensions/shortcuts','chrome://settings/downloads']);
  await node('#copy-extension-id').click();
  assert.equal(clipboard,extensionId);
  const submit=async value=>{form.elements.captureMode.value=value;await form.submit({preventDefault(){}});};
  await submit('windows');
  assert.equal(mode,undefined);
  assert.match(node('#mode-status').textContent,/許可されません/);
  allowNative=true;
  await submit('windows');
  assert.equal(mode,'windows');
  assert.equal(node('#allow-downloads').disabled,true);
  assert.deepEqual(requests,['nativeMessaging','nativeMessaging']);
  await submit('standalone');
  assert.deepEqual(revocations,['nativeMessaging']);
  assert.equal(granted.has('nativeMessaging'),false);
  await node('#allow-downloads').click();
  assert.equal(requests.at(-1),'downloads');
  assert.match(node('#download-status').textContent,/許可済み/);
});

test('offscreen conversion preserves multi-megabyte PNG bytes without any network URL',async()=>{
  let handler;
  const id='extension-id';
  vm.runInNewContext(blob,{chrome:{runtime:{id,onMessage:{addListener:fn=>handler=fn}}},
    URL,Uint8Array,Blob,atob});
  const bytes=Buffer.alloc(12*1024*1024,0x8d);
  bytes.set([137,80,78,71,13,10,26,10]);
  let res;
  const msg={recipient:'stream-snap-blob',png:bytes.toString('base64')};
  handler(msg,{id,tab:{id:4}},x=>res=x);
  assert.equal(res,undefined);
  handler(msg,{id},x=>res=x);
  assert.ok(res.url.startsWith('blob:'));
  assert.deepEqual(Buffer.from(await (await fetch(res.url)).arrayBuffer()),bytes);
  URL.revokeObjectURL(res.url);
});