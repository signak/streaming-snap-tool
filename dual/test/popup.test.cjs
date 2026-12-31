const {readFileSync}=require('node:fs');
const {join}=require('node:path');
const {test}=require('node:test');
const assert=require('node:assert/strict');
const vm=require('node:vm');
const code=readFileSync(join(__dirname,'../extension/popup.js'),'utf8');
function popup({mode='standalone',pinned=false,details={},issue,repinNotice}={}){
  const nodes=new Map();
  for(const name of ['#pin','#shoot','#result','#mode','#guide','#settings','#windows-details','#windows-key','#windows-folder','#target-details','#target-title','#issue','#issue-heading','#issue-cause','#issue-causes','#issue-cause-1','#issue-cause-2','#issue-note','#issue-step-1','#issue-step-2','#issue-step-3']){
    nodes.set(name,{addEventListener(key,fn){this[key]=fn}});
  }
  const calls=[];
  const doc={querySelector:n=>nodes.get(n)};
  let listener, storageChanged;
  const original = {id:24,title:'固定した模擬動画A'};
  const target = {id:56,title:'<模擬動画B>'};
  const chrome={runtime:{id:'example',onMessage:{addListener:fn=>listener=fn},
    sendMessage:async msg=>{
      calls.push([msg.type,msg.tabId]);
      if(msg.type==='windows-details') return details;
      if(msg.type==='pin-current')storageChanged({target:{newValue:target}},'session');
      return msg.type==='pin-current'?{ok:true,size:'1920×1080'}:{ok:true};
    },
    openOptionsPage:()=>calls.push(['settings'])},
    storage:{local:{get:async()=>({captureMode:mode})},session:{get:async()=>({target:pinned?original:undefined,captureIssue:issue,repinNotice})},onChanged:{addListener:fn=>storageChanged=fn}},
    tabs:{query:async()=>[{id:56}]},commands:{getAll:async()=>[]},permissions:{contains:async()=>true}};
  vm.runInNewContext(code,{document:doc,chrome});
  return {nodes,calls,issue(newValue){storageChanged({captureIssue:{newValue}},'session');},clear(){storageChanged({target:{oldValue:target}},'session');},notify(value){details=value;listener({type:'windows-details-changed'},{id:'example'});}};
}
test('store popup pins then shoots without a keyboard shortcut or native host',async()=>{
  const x=popup(); await new Promise(setImmediate);
  assert.equal(x.nodes.get('#mode').textContent,'Chrome拡張単体');
  assert.equal(x.nodes.get('#shoot').disabled,true);
  await x.nodes.get('#pin').click();
  assert.equal(x.nodes.get('#shoot').disabled,false);
  assert.equal(x.nodes.get('#target-title').textContent,'<模擬動画B>');
  await x.nodes.get('#shoot').click();
  assert.deepEqual(x.calls,[['pin-current',56],['capture-now',undefined]]);
  assert.match(x.nodes.get('#result').textContent,/開始/);
});
test('Windows mode never offers a browser capture button',async()=>{
  const x=popup({mode:'windows',pinned:true}); await new Promise(setImmediate);
  assert.equal(x.nodes.get('#mode').textContent,'Windows連携');
  assert.equal(x.nodes.get('#target-title').textContent,'固定した模擬動画A');
  await x.nodes.get('#pin').click();
  assert.equal(x.nodes.get('#target-title').textContent,'<模擬動画B>');
  x.clear();
  assert.equal(x.nodes.get('#target-details').hidden,true);
  assert.equal(x.nodes.get('#target-title').textContent,'');
  assert.equal(x.nodes.get('#shoot').disabled,true);
});
test('Windows details show live host values; old or disconnected host does not leave stale values',async()=>{
  const x=popup({mode:'windows', details:{key:'Pause',folder:'C:/Captures'}});
  await new Promise(setImmediate);
  assert.equal(x.nodes.get('#windows-details').hidden,false);
  assert.equal(x.nodes.get('#windows-key').textContent,'Pause');
  assert.equal(x.nodes.get('#windows-folder').textContent,'C:/Captures');
  x.notify({key:'Ctrl+Shift+F9'});
  await new Promise(setImmediate);
  assert.equal(x.nodes.get('#windows-key').textContent,'Ctrl+Shift+F9');
  assert.match(x.nodes.get('#windows-folder').textContent,/未取得/);
  x.notify({});
  await new Promise(setImmediate);
  assert.match(x.nodes.get('#windows-key').textContent,/未取得/);
});

test('popup opened after an error shows its reason and recovery steps, then clears on success',async()=>{
  const issue={cause:'撮影キー「Pause」は、別のアプリやWindowsで使用中です。',
    steps:['設定を開く','キーを設定して保存','ACTが出たら撮影']};
  const x=popup({mode:'windows',pinned:true,issue});
  await new Promise(setImmediate);
  assert.equal(x.nodes.get('#issue').hidden,false);
  assert.match(x.nodes.get('#issue-cause').textContent,/Pause.*使用中/);
  assert.equal(x.nodes.get('#issue-step-3').textContent,'ACTが出たら撮影');
  x.issue(undefined);
  assert.equal(x.nodes.get('#issue').hidden,true);
  x.issue({cause:'保存できません',steps:['フォルダを確認']});
  assert.equal(x.nodes.get('#issue').hidden,false);
  assert.equal(x.nodes.get('#issue-step-2').hidden,true);
});


test('opening after target loss shows page movement and mode-specific return to saving',async()=>{
  for(const [mode,last] of [['standalone',/今すぐ撮影/],['windows',/ACT.*Windows側/]]){
    const x=popup({mode,repinNotice:'navigated'}); await new Promise(setImmediate);
    assert.equal(x.nodes.get('#shoot').disabled,true);
    assert.match(x.nodes.get('#issue-heading').textContent,/指定が外れ/);
    assert.match(x.nodes.get('#issue-cause').textContent,/ページが移動/);
    assert.match(x.nodes.get('#issue-step-2').textContent,/このタブの動画を撮影/);
    assert.match(x.nodes.get('#issue-step-3').textContent,last);
    await x.nodes.get('#pin').click();
    assert.equal(x.nodes.get('#issue').hidden,true);
  }
});

test('visibility details and note appear only for the relevant issue',async()=>{
  const x=popup({pinned:true,issue:{cause:'次のいずれかの原因が考えられます。',
    causes:['撮影対象のタブが表示されていません。','ウィンドウが最小化されています。'],
    steps:['ウィンドウを元に戻す','タブを表示する','再撮影する'],note:'別のウィンドウの背後にあっても構いません。'}});
  await new Promise(setImmediate);
  assert.equal(x.nodes.get('#issue-causes').hidden,false);
  assert.match(x.nodes.get('#issue-cause-2').textContent,/最小化/);
  assert.equal(x.nodes.get('#issue-note').hidden,false);
  x.issue({cause:'ウィンドウが最小化されています。',steps:['ウィンドウを元に戻す'],note:'背後にあっても構いません。'});
  assert.equal(x.nodes.get('#issue-causes').hidden,true);
  assert.equal(x.nodes.get('#issue-note').hidden,false);
  x.issue({cause:'保存できません',steps:['フォルダを確認']});
  assert.equal(x.nodes.get('#issue-note').hidden,true);
});
