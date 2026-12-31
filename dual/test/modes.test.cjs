const {readFileSync}=require('node:fs');
const {join}=require('node:path');
const {test}=require('node:test');
const assert=require('node:assert/strict');
const vm=require('node:vm');
const files=join(__dirname,'../extension');
const source=n=>readFileSync(join(files,n),'utf8');

function app({mode, granted=true, state='complete', embedded=false, nativeGranted=mode === "windows", deferAt, shortcut='Ctrl+Shift+1'}={}) {
  const hooks={}, badges=[], outputs=[], native=[], calls=[];
  const local={}, session={};
  let zaikoGranted=true;
  let ready;
  const deferred=new Promise(resolve=>{ready=resolve;});
  const waitAt=kind=>deferAt===kind ? new Promise(resolve=>{deferAt=undefined;ready(resolve);}) : undefined;
  if(mode) local.captureMode=mode;
  let offscreen=false, opens=0, closes=0, nativeHandler, permission=granted, removingTarget;
  const ev=name=>({addListener(fn){hooks[name]=fn},hasListener(fn){return hooks[name]===fn}});
  const storage=data=>({get:async k=>Array.isArray(k)?Object.fromEntries(k.map(key=>[key,data[key]])):({[k]:data[k]}),set:async values=>Object.assign(data,values),remove:async n=>{if(n==='target'&&removingTarget)await removingTarget;delete data[n]}});
  const host={
    onMessage:{addListener:fn=>nativeHandler=fn},onDisconnect:ev('disconnect'),
    postMessage:m=>native.push(m),disconnect(){calls.push('disconnect')}
  };
  const origin='chrome-extension://abcdefghijklmnopabcdefghijklmnop/';
  const url='https://example.test/watch';
  const image={width:3840,height:2160,png:'iVBORw0KGgo='};
  let selected=3, windowState='normal';
  const chrome={
    runtime:{id:'abcdefghijklmnopabcdefghijklmnop',getManifest:()=>({permissions:['nativeMessaging']}),getURL:f=>origin+f,getContexts:async()=>offscreen?[{}]:[],
      onMessage:ev('runtime'),connectNative(){calls.push('connect');return host},
      sendMessage:async m=>{if(m.type==='windows-details-changed')return;assert.equal(m.png,image.png);await waitAt('blob');return {url:'blob:'+origin+'one'}}},
    offscreen:{async createDocument(info){assert.deepEqual([...info.reasons],['BLOBS']);offscreen=true; opens++},
      async closeDocument(){offscreen=false;closes++}},
    permissions:{onAdded:ev('permissionsAdded'),onRemoved:ev('permissionsRemoved'),remove:async()=>{nativeGranted=false;return true},contains:async o=>o.origins?zaikoGranted:o.permissions.includes('nativeMessaging')?nativeGranted:permission},
    storage:{local:storage(local),session:storage(session),onChanged:ev('mode')},
    action:{onClicked:ev('pin'),setBadgeText:async v=>badges.push(v.text),setTitle:async v=>calls.push(v.title)},
    commands:{onCommand:ev('command'),getAll:async()=>[{name:'capture-frame',shortcut}]},
    downloads:{onChanged:ev('download'),download:async o=>{outputs.push(o);return 74},
      search:async()=>[{state}]},
    windows:{get:async()=>({state:windowState})},
    tabs:{get:async id=>({id,windowId:1,url,splitViewId:9,title:'模擬動画A'}),onUpdated:ev('update'),onRemoved:ev('remove'),
      query:async()=>selected == null ? [] : [{id:selected,windowId:1,splitViewId:selected===99?3:9}],
      sendMessage:async (id,mes,opt)=>{calls.push(['embedded',id,mes.type,opt.documentId]);await waitAt('frame');return image}},
    scripting:{executeScript:async({target,args})=>{
      assert.equal(target.tabId,3);
      if(args[2]?.type==='embed-check')return [{result:{ok:true}}];
      if(args[0]===null)return [{result:{url,token:'picked',width:3840,height:2160}}];
      return [{result:image}];
    }}
  };
  const box=vm.createContext({chrome,URL,Date,crypto:{randomUUID:()=> '11111111-2222-4333-8444-555555555555'},setTimeout,clearTimeout,
    importScripts(...list){for(const n of list)vm.runInContext(source(n),box);}});
  vm.runInContext(source('worker.js'),box);
  return {
    async pin(){const result=await hooks.pin({id:3,url,title:'模擬動画A'});if(embedded)session.target.embed={documentId:'player-frame',nonce:'n'};return result},
    switchTo(value,url='options.html'){return new Promise(resolve=>{
      const accepted=hooks.runtime({type:'set-capture-mode',mode:value},{id:chrome.runtime.id,url:origin+url},resolve);
      if(!accepted)resolve(undefined);
    })},
    deferTargetRemoval(){return new Promise(resolve=>{removingTarget=new Promise(done=>resolve(done));});},
    grantNative(){nativeGranted=true},
    setNativeUnavailable(){delete chrome.runtime.connectNative},
    hostError(message){nativeHandler({type:'error',message});},
    hostReady(){nativeHandler({type:'ready',key:'Pause',folder:'Captures'})},
    staleDisconnect(){hooks.disconnect()},
    mode:()=>local.captureMode,
    press:()=>hooks.command('capture-frame'),
    event:(state,id=74)=>hooks.download({id,state:{current:state}}),
    navigate:(id=3)=>hooks.update(id,{status:'loading'}),
    closeTab:()=>hooks.remove(3),
    pinInvalid:()=>hooks.pin({id:3,url:'chrome://settings'}),
    hostCapture(id){nativeHandler({type:'capture',id});},
    async revokeNative(){nativeGranted=false; hooks.permissionsRemoved({permissions:['nativeMessaging']}); await new Promise(setImmediate);},
    waitDeferred:()=>deferred,
    grantZaiko(){zaikoGranted=true;},
    revokeZaikoSilently(){zaikoGranted=false;},
    async revokeZaiko(){zaikoGranted=false;hooks.permissionsRemoved({origins:['https://live.zaiko.services/*']});await new Promise(setImmediate);},
    setState:x=>{state=x},select:id=>{selected=id},window:s=>{windowState=s}, revoke:()=>{permission=false},
    badges,outputs,native,calls,session,counts:()=>[opens,closes]
  };
}

test('default Chrome-only, split pane, original 4K frame, download subfolder and completion',async()=>{
  const x=app(); await x.pin(); x.select(4); await x.press();
  assert.equal(x.session.target.title,'模擬動画A');
  assert.equal(x.outputs.length,1);
  assert.match(x.outputs[0].filename,/^SnapedPictures\/stream-.+\.png$/);
  assert.equal(x.outputs[0].saveAs,false);
  assert.equal(x.badges.at(-1),'PNG');
  assert.equal(x.calls.includes('connect'),false);
  assert.deepEqual(x.counts(),[1,1]);
  assert.match(x.calls.at(-1),/3840×2160/);
});
test('download permission is optional and denied access never captures',async()=>{
  const x=app({granted:false}); await x.pin(); await x.press();
  assert.equal(x.outputs.length,0); assert.equal(x.badges.at(-1),'ERR');
});
test('Windows and Chrome triggers are exclusive, and switching releases the native port',async()=>{
  const x=app({mode:'windows'}); await x.pin(); await x.press();
  assert.equal(x.outputs.length,0);
  x.hostCapture(5); await new Promise(setImmediate);
  assert.equal(x.native[0].type,'image');
  await x.switchTo('standalone'); assert.ok(x.calls.includes('disconnect'));
  assert.equal(x.session.target,undefined);
  x.hostCapture(6); await new Promise(setImmediate); assert.equal(x.native.length,1);
  await x.pin(); await x.press(); assert.equal(x.outputs.length,1);
});
test('mode change waits for cleanup, rejects premature pinning, and can switch back without a new worker',async()=>{
  const x=app({mode:'windows'});
  await x.pin();x.hostReady();await new Promise(setImmediate);
  assert.equal(x.badges.at(-1),'ACT');
  const release=await x.deferTargetRemoval();
  const switching=x.switchTo('standalone');
  assert.match((await x.pin()).error,/切り替え中/);
  x.staleDisconnect();
  assert.equal(x.badges.at(-1),'ACT');
  release();
  assert.equal((await switching).ok,true);
  assert.equal(x.session.target,undefined);
  assert.equal((await x.pin()).ok,true);await x.press();
  assert.equal(x.outputs.length,1);
  x.grantNative();
  assert.equal((await x.switchTo('windows')).ok,true);
  assert.equal((await x.pin()).ok,true);
  x.hostReady();x.hostCapture(8);await new Promise(setImmediate);
  assert.equal(x.badges.at(-1),'ACT');
  assert.equal(x.native[0].type,'image');
  assert.equal(x.outputs.length,1);
});
test('only the options page can switch modes and restarting is suggested only if the granted native API is absent',async()=>{
  const x=app();
  assert.equal(await x.switchTo('windows','popup.html'),undefined);
  assert.match((await x.switchTo('windows')).error,/許可/);
  assert.equal(x.mode(),undefined);
  x.grantNative();x.setNativeUnavailable();
  const result=await x.switchTo('windows');
  assert.equal(result.ok,true);
  assert.match(result.warning,/Chromeを再起動/);
  assert.match((await x.pin()).error,/Chromeを再起動/);
  assert.equal(x.outputs.length,0);
});

test('one outstanding download; interruption does not imply success or leave a blob open',async()=>{
  const x=app({state:'in_progress'}); await x.pin(); await x.press(); await x.press();
  assert.equal(x.outputs.length,1);
  x.event('interrupted'); await new Promise(setImmediate);
  assert.equal(x.session.chromeDownload,undefined);
  assert.deepEqual(x.counts(),[1,1]);
  assert.equal(x.badges.at(-1),'ERR');
});
test('standalone uses the previously pinned embedded document; unrelated or minimized never saves',async()=>{
  const x=app({embedded:true}); await x.pin(); x.select(4); await x.press();
  assert.equal(x.outputs.length,1);
  assert.deepEqual(x.calls.find(Array.isArray),['embedded',3,'streamSnapZaikoCapture','player-frame']);
  x.select(99); await x.press(); x.select(3);x.window('minimized'); await x.press();
  assert.equal(x.outputs.length,1);
});
test('optional grants are independent',()=>{
  const m=JSON.parse(source('manifest.json'));
  assert.deepEqual(m.optional_permissions,['downloads','nativeMessaging']);
  assert.deepEqual(m.optional_host_permissions,['https://live.zaiko.services/*']);
  assert.ok(!m.permissions.includes('downloads') && !m.permissions.includes('nativeMessaging'));
  assert.notEqual(m.commands['capture-frame'].global,true);
  assert.equal(m.commands['capture-frame'].suggested_key.default,'Ctrl+Shift+1');
});

test('Windows mode without a grant never connects or falls back to Chrome downloads',async()=>{
  const x=app({mode:'windows',nativeGranted:false});
  await x.pin(); await x.press();
  assert.equal(x.calls.includes('connect'),false);
  assert.equal(x.outputs.length,0);
  assert.match(x.calls.at(-1),/接続許可/);
});
test('revoking the native grant disconnects and prevents queued captures',async()=>{
  const x=app({mode:'windows'}); await x.pin(); await x.revokeNative();
  assert.ok(x.calls.includes('disconnect'));
  assert.equal(x.session.target,undefined);
  x.hostCapture(2); await x.press(); await new Promise(setImmediate);
  assert.equal(x.native.length,0); assert.equal(x.outputs.length,0);
});
test('an unrelated completion does not suppress the pending capture completion',async()=>{
  const x=app({state:'in_progress'}); await x.pin(); await x.press();
  x.event('complete',99);
  x.event('complete');
  await new Promise(setImmediate);
  assert.equal(x.badges.at(-1),'PNG');
  assert.equal(x.session.chromeDownload,undefined);
  assert.deepEqual(x.counts(),[1,1]);
});

test('a closed, navigated or unsuccessfully pinned target releases the Windows host',async()=>{
  for(const invalidation of ['closeTab','navigate','pinInvalid']){
    const x=app({mode:'windows'}); await x.pin();
    await x[invalidation]();
    assert.equal(x.session.target,undefined);
    assert.ok(x.calls.includes('disconnect'),invalidation);
    x.hostCapture(7);
    await new Promise(setImmediate);
    assert.equal(x.native.length,0);
    await x.pin();
    assert.equal(x.calls.filter(v=>v==='connect').length,2);
  }
});

test('ZAIKO grant removal invalidates before download starts, even if re-enabled',async()=>{
  const x=app({embedded:true,deferAt:'blob'});
  await x.pin();
  const capture=x.press();
  const release=await x.waitDeferred();
  await x.revokeZaiko();
  x.grantZaiko();
  release();
  assert.match((await capture).error,/許可|変更/);
  assert.equal(x.outputs.length,0);
  assert.equal(x.session.target,undefined);
  assert.deepEqual(x.counts(),[1,1]);
  await x.pin(); await x.press(); assert.equal(x.outputs.length,1);
});

test('ZAIKO grant removal during frame processing prevents Windows image dispatch',async()=>{
  const x=app({mode:'windows',embedded:true,deferAt:'frame'});
  await x.pin(); x.hostCapture(10);
  const release=await x.waitDeferred();
  await x.revokeZaiko(); release();
  await new Promise(setImmediate);
  assert.equal(x.native.some(msg=>msg.type==='image'),false);
  assert.equal(x.session.target,undefined);
  assert.ok(x.calls.includes('disconnect'));
});

test('ZAIKO permission is checked again before saving even without a removal event', async()=>{
  const x=app({embedded:true,deferAt:'blob'});
  await x.pin(); const capture=x.press();
  const release=await x.waitDeferred();
  x.revokeZaikoSilently(); release();
  assert.match((await capture).error,/許可/);
  assert.equal(x.outputs.length,0);
});


test('a Windows hotkey conflict persists across popup reopen and repin, then clears on host ready', async()=>{
  const x=app({mode:'windows'}); await x.pin();
  x.hostError('Pause を登録できません。Windows エラー 1409'); await new Promise(setImmediate);
  assert.match(x.session.captureIssue.cause,/Pause.*使用中/);
  assert.match(x.session.captureIssue.steps[1],/キーを設定.*終了.*保存/);
  assert.match(x.session.captureIssue.steps[2],/ACT/);
  await x.pin(); await new Promise(setImmediate);
  assert.equal(x.badges.at(-1),'ERR');
  assert.match(x.session.captureIssue.cause,/使用中/);
  x.hostReady(); await new Promise(setImmediate);
  assert.equal(x.session.captureIssue,undefined);
  assert.equal(x.badges.at(-1),'ACT');
});
test('Windows disconnect and Chrome download permission have distinct troubleshooting', async()=>{
  const win=app({mode:'windows'}); await win.pin();
  win.staleDisconnect(); await new Promise(setImmediate);
  assert.match(win.session.captureIssue.steps[0],/登録済み/);
  assert.equal(win.badges.at(-1),'ERR');
  const local=app({granted:false}); await local.pin(); await local.press();
  assert.match(local.session.captureIssue.steps[0],/Chromeダウンロードを許可/);
});


test('only the fixed tab loses capture on navigation; pending PNG completion keeps the reselection notice',async()=>{
  const x=app({state:'in_progress'}); await x.pin(); await x.navigate(4);
  assert.equal(x.session.repinNotice,undefined);
  assert.equal(x.session.target.id,3);
  await x.press(); await x.navigate();
  assert.equal(x.session.target,undefined);
  assert.equal(x.session.repinNotice,'navigated');
  assert.equal(x.badges.at(-1),'STOP');
  x.event('complete'); await new Promise(setImmediate);
  assert.equal(x.session.repinNotice,'navigated');
  await x.press();
  assert.equal(x.outputs.length,1);
  assert.equal(x.session.captureIssue,undefined);
  await x.pin();
  assert.equal(x.session.repinNotice,undefined);
  await x.closeTab();
  assert.equal(x.session.repinNotice,'closed');
});


test('waiting to connect and an unassigned key show STOP, but an unassigned key allows the popup button',async()=>{
  const win=app({mode:'windows'}); await win.pin();
  assert.equal(win.badges.at(-1),'STOP');
  assert.match(win.session.captureIssue.cause,/接続/);
  win.hostReady(); await new Promise(setImmediate);
  assert.equal(win.badges.at(-1),'ACT');
  const local=app({shortcut:''}); await local.pin();
  assert.equal(local.badges.at(-1),'STOP');
  assert.match(local.session.captureIssue.cause,/今すぐ撮影/);
  await local.press();
  assert.equal(local.outputs.length,1);
  assert.equal(local.badges.at(-1),'STOP');
});

test('visibility errors name a confirmed cause and keep the target pinned for retry',async()=>{
  const x=app(); await x.pin();
  x.select(99); await x.press();
  assert.equal(x.badges.at(-1),'ERR');
  assert.match(x.session.captureIssue.cause,/タブが表示されていません/);
  assert.deepEqual([...x.session.captureIssue.causes],[]);
  assert.match(x.session.captureIssue.note,/背後にあっても.*前面/);
  x.window('minimized'); await x.press();
  assert.match(x.session.captureIssue.cause,/最小化されています/);
  assert.deepEqual([...x.session.captureIssue.causes],[]);
  x.window('normal'); x.select(null); await x.press();
  assert.equal(x.session.captureIssue.cause,'次のいずれかの原因が考えられます。');
  assert.match(x.session.captureIssue.causes[0],/タブが表示されていません/);
  assert.match(x.session.captureIssue.causes[1],/最小化されています/);
  assert.equal(x.outputs.length,0);
  assert.equal(x.session.target.id,3);
  x.select(4); await x.press();
  assert.equal(x.outputs.length,1);
  assert.equal(x.session.captureIssue,undefined);
});

test('a Windows host capture error can round-trip its confirmed visibility cause',async()=>{
  const x=app({mode:'windows'}); await x.pin(); x.hostReady();
  x.window('minimized'); x.hostCapture(7); await new Promise(setImmediate);
  const reply=x.native.at(-1);
  assert.equal(reply.type,'captureError');
  assert.match(reply.message,/最小化されています/);
  x.hostError(reply.message); await new Promise(setImmediate);
  assert.equal(x.badges.at(-1),'ERR');
  assert.equal(x.session.captureIssue.cause,reply.message);
  assert.match(x.session.captureIssue.note,/背後/);
});
