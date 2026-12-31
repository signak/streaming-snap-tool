importScripts('video.js', 'standalone.js', 'native.js');

const nativePermission = {permissions:['nativeMessaging']};
const captureMode = async () => (await chrome.storage.local.get('captureMode')).captureMode === 'windows' ? 'windows' : 'standalone';
const HOST_NAME = 'jp.streaming_snap_tool.app';
function supportedPage(url) {
  if (typeof url !== 'string') return false;
  try {
    const page = new URL(url);
    return page.protocol === 'https:' ||
      (page.origin === 'http://127.0.0.1:8765' && page.pathname === '/fixture.html');
  } catch { return false; }
}

function eligible(target, active) {
  if (!active || target.windowId !== active.windowId) return false;
  return target.id === active.id || (
    Number.isInteger(target.splitViewId) && target.splitViewId >= 0 &&
    target.splitViewId === active.splitViewId
  );
}

const hiddenTab = '撮影対象のタブが表示されていません。';
const minimizedWindow = '撮影対象のタブがあるChromeウィンドウが最小化されています。';
const uncertainVisibility = '撮影対象を表示できているか確認できませんでした。';

function visibilityIssue(title) {
  const uncertain = title === uncertainVisibility;
  const causes = uncertain ? [hiddenTab,minimizedWindow] : [];
  const steps = [];
  if (title !== hiddenTab) steps.push('Chromeウィンドウが最小化されていれば、元に戻します。');
  if (title !== minimizedWindow) steps.push('撮影対象のタブを選ぶか、分割表示で撮影対象が見えるようにします。');
  steps.push('もう一度撮影します。撮影対象を指定し直す必要はありません。');
  return {
    cause:uncertain ? '次のいずれかの原因が考えられます。' : title,
    causes,steps,
    note:'最小化していなければ、Chromeウィンドウは別のウィンドウの背後にあっても構いません。保存した画像に問題がある場合は、Chromeを前面に出して撮影してください。'
  };
}

function captureIssue(text, title) {
  if ([hiddenTab,minimizedWindow,uncertainVisibility].includes(title)) return visibilityIssue(title);
  const hotkey = /^([a-z0-9+ ]{1,64}) を登録できません。Windows エラー (\d+)$/i.exec(title);
  if (hotkey) {
    const key = hotkey[1].trim();
    return {cause:hotkey[2] === '1409' ? '撮影キー「' + key + '」は、別のアプリやWindowsで使用中です。'
      : 'Windowsが撮影キー「' + key + '」を受け付けませんでした。',
      steps:[
        'Windowsの通知領域（「^」の中も確認）で、ライブSS撮影ツールのアイコンをクリックします。',
        '「キーを設定」で別のキーを選び「保存」します。元のキーを使うなら、競合するアプリを終了し、キーを変えずに「保存」します。',
        '拡張アイコンが「ACT」になったら撮影キーを押します。動画の再固定は不要です。'
      ]};
  }
  if (text === 'HOST') return {
    cause:/許可が取り消/.test(title) ? 'ChromeのWindows連携の許可が無効になっています。' :
      /切断/.test(title) ? 'Windows撮影ホストとの接続が切れました。' : 'ChromeがWindows撮影ホストに接続できません。',
    steps:/許可が取り消/.test(title) ?
      ['拡張の「設定・使い方」で「Windows連携」を選び直し、Chromeの接続を許可します。','動画を固定し直し、「ACT」が出たら撮影キーを押します。'] :
      ['Windowsの連携設定ツールで「登録済み」か確認します。未登録ならChrome拡張のIDで登録してください。','動画を固定し直し、「ACT」が出たら撮影キーを押します。']
  };
  let steps;
  if (/ZAIKO|live\.zaiko\.services/.test(title)) {
    steps = ['撮影が許可された公演の場合は、拡張の「設定・使い方」でZAIKOの撮影を有効にします。','再生ページを読み込み直し、動画を再生してから固定し直します。'];
  } else if (/ダウンロード|保存機能/.test(title)) {
    steps = /再起動/.test(title) ?
      ['Chromeを再起動します。','動画を再生し、撮影対象を固定し直して保存します。'] : /許可/.test(title) ?
      ['拡張の「設定・使い方」で「Chromeダウンロードを許可」を押します。','固定した動画を表示し、「今すぐ撮影」または撮影キーを使います。'] :
      ['Chromeのダウンロード一覧で、保存先の確認や中断の表示がないか確認します。','確認が済んだら、もう一度撮影します。'];
  } else if (/保存できません|設定が読み込め/.test(title)) {
    steps = ['Windowsの通知領域でライブSS撮影ツールの設定を開きます。','書き込み可能なローカルフォルダを保存先に選び、「保存」を押してからもう一度撮影します。'];
  } else if (/保護された動画|読み出しを許可していません/.test(title)) {
    steps = ['この動画は撮影できません。撮影が許可され、読み出し可能な別の動画でお試しください。'];
  } else if (/Windows連携|Chromeを再起動/.test(title)) {
    steps = ['拡張の「設定・使い方」で「Windows連携」と接続許可を確認します。','Chromeの再起動を求められた場合は再起動し、動画を固定し直して撮影します。'];
  } else {
    steps = ['撮影が許可され、Chromeで再生できる動画を1つ表示します。','「このタブの動画を撮影」で固定し直し、設定した方法でもう一度撮影します。'];
  }
  const cause = title.startsWith('PNGを保存できません:') ? 'Windowsの保存先に画像を書き込めませんでした。'
    : /[ぁ-んァ-ヶ一-龠]/.test(title) ? title.slice(0,240) : '動画の固定または撮影を完了できませんでした。';
  return {cause,steps};
}

async function badge(text, title, notice) {
  const issue = notice ?? (text === 'ERR' || text === 'HOST' ? captureIssue(text,title) : null);
  const update = issue ? chrome.storage.session.set({captureIssue:issue}) : chrome.storage.session.remove('captureIssue');
  await Promise.all([update,chrome.action.setBadgeText({text:text === 'HOST' ? 'ERR' : text}),chrome.action.setTitle({title})]);
}

const unassignedShortcut = {
  heading:'撮影キーが未設定です',
  cause:'ショートカットでは撮影できませんが、「今すぐ撮影」からは保存できます。',
  steps:['キーボードで撮影したい場合は「設定・使い方」から「Chromeの撮影キー設定」を開きます。',
         'この拡張のショートカットを割り当て、動画を固定し直してください。']
};

const noTarget = () => badge('STOP','撮影対象が指定されていません。動画を固定してください。');
chrome.runtime.onInstalled?.addListener(noTarget);
chrome.runtime.onStartup?.addListener(noTarget);


const ZAIKO_ORIGIN = 'https://live.zaiko.services';
const zaikoPermission = {origins:[ZAIKO_ORIGIN + '/*']};
const pendingFrames = new Map();

async function runOnTab(id,args) {
  const [{result}] = await chrome.scripting.executeScript({target:{tabId:id},func:videoOnPage,args});
  return result;
}

let zaikoEpoch = 0;
let zaikoCleanup = Promise.resolve();

async function bindZaikoDocument(msg,sender) {
  const pending = pendingFrames.get(msg.nonce);
  if (!pending || pending.tabId !== sender.tab?.id || sender.origin !== ZAIKO_ORIGIN ||
      !(sender.frameId > 0) || typeof sender.documentId !== 'string' ||
      pending.documents.has(sender.documentId) || pending.documents.size >= 32) return;
  pending.documents.add(sender.documentId);
  const probe = await pending.probe;
  if (!probe?.ok || !await chrome.permissions.contains(zaikoPermission) ||
      pendingFrames.get(msg.nonce) !== pending) return;
  const {documentId,frameId} = sender;
  const bound = await chrome.tabs.sendMessage(pending.tabId,{type:'streamSnapZaikoPin',path:probe.path},
                                             {documentId});
  if (!bound?.matched || pendingFrames.get(msg.nonce) !== pending) return;
  if (bound.error || typeof bound.token !== 'string' || !Number.isInteger(bound.width) ||
      !Number.isInteger(bound.height) || bound.width < 1 || bound.width > 3840 ||
      bound.height < 1 || bound.height > 2160) {
    pending.finish({error:bound.error ?? '埋め込み動画を固定できません。'});
    return;
  }
  pending.finish({token:bound.token,width:bound.width,height:bound.height,
                  embed:{nonce:msg.nonce,documentId,frameId,path:probe.path}});
}

async function pinZaikoFrame(tabId,url) {
  if (!await chrome.permissions.contains(zaikoPermission)) {
    throw new Error('拡張のオプションで live.zaiko.services へのアクセスを許可してください。');
  }
  const nonce = crypto.randomUUID();
  const probeTask = runOnTab(tabId,[url,null,{type:'embed-probe',nonce}]);
  let finish;
  const result = new Promise(resolve => {
    const timer = setTimeout(()=>finish({error:'埋め込み枠を確認できません。ZAIKOの再生ページを再読み込みし、再選択してください。'}),2200);
    finish = value => {
      clearTimeout(timer);
      pendingFrames.delete(nonce);
      resolve(value);
    };
    pendingFrames.set(nonce,{tabId,finish,probe:probeTask,documents:new Set()});
  });
  try {
    const probe = await probeTask;
    if (!probe?.ok) throw new Error(probe?.error ?? '埋め込み枠の確認に失敗しました。');
    const bound = await result;
    if (bound.error) throw new Error(bound.error);
    return bound;
  } finally {
    finish({error:'埋め込み枠の確認を終了しました。'});
  }
}

async function captureZaikoFrame(target) {
  if (!await chrome.permissions.contains(zaikoPermission)) {
    throw new Error('live.zaiko.services へのアクセス許可が取り消されました。');
  }
  const check = await runOnTab(target.id,[target.url,null,{type:'embed-check',nonce:target.embed.nonce}]);
  if (!check?.ok) throw new Error(check?.error ?? '埋め込み枠を確認できません。');
  try {
    return await chrome.tabs.sendMessage(target.id,{type:'streamSnapZaikoCapture',token:target.token,path:target.embed.path},
                                         {documentId:target.embed.documentId});
  } catch {
    throw new Error('固定した埋め込み動画への接続が切れました。撮影対象を再選択してください。');
  }
}

const zaikoRevoked = 'ZAIKOの撮影許可または撮影対象が変更されました。動画を固定し直してください。';

async function checkZaikoCapture({target, grantEpoch}) {
  if (!target.embed) return;
  const check = await runOnTab(target.id,[target.url,null,{type:'embed-check',nonce:target.embed.nonce}]);
  if (!check?.ok) throw new Error(check?.error ?? zaikoRevoked);
  const {target:current} = await chrome.storage.session.get('target');
  if (current?.id !== target.id || current?.embed?.nonce !== target.embed.nonce ||
      !await chrome.permissions.contains(zaikoPermission) || grantEpoch !== zaikoEpoch) {
    throw new Error(zaikoRevoked);
  }
}

function invalidateZaiko() {
  ++zaikoEpoch;
  for (const pending of pendingFrames.values()) pending.finish({error:zaikoRevoked});
  zaikoCleanup = zaikoCleanup.catch(()=>{}).then(async () => {
    const {target} = await chrome.storage.session.get('target');
    if (!target?.embed) return;
    disconnectNativeHost();
    await chrome.storage.session.remove('target');
    await badge('STOP',zaikoRevoked,captureIssue('ERR',zaikoRevoked));
  });
  void zaikoCleanup.catch(()=>{});
}

let pinning = false;
async function pinVideo(tab) {
  if (pinning) return {error:'撮影対象を確認中です。'};
  pinning = true;
  try { return await pinCurrentVideo(tab); }
  finally { pinning = false; }
}

async function pinCurrentVideo(tab) {
  if (modeChange) return {error:'撮影モードの切り替え中です。設定画面で保存が完了してから動画を固定してください。'};
  const epoch = modeEpoch;
  try {
    if (!Number.isInteger(tab.id) || (tab.url && !supportedPage(tab.url))) {
      throw new Error('撮影を許可されたHTTPSページ、またはローカル模擬動画を開いてください。');
    }
    await zaikoCleanup;
    const grantEpoch = zaikoEpoch;
    const result = await runOnTab(tab.id,[null]);
    if (!supportedPage(result?.url) || result.error) throw new Error(result?.error ?? '撮影対象を選択できません。');
    const source = result.embedded ? await pinZaikoFrame(tab.id,result.url) : result;
    if (epoch !== modeEpoch) return modeChanged();
    if (!source.token || !Number.isInteger(source.width) || !Number.isInteger(source.height)) throw new Error('動画の固定に失敗しました。');
    if (source.embed && (!await chrome.permissions.contains(zaikoPermission) || grantEpoch !== zaikoEpoch)) {
      throw new Error(zaikoRevoked);
    }
    const title = tab.title?.trim() || '';
    await chrome.storage.session.set({target: {id:tab.id,url:result.url,token:source.token,embed:source.embed ?? null,title}});
    const mode = await captureMode();
    if (epoch !== modeEpoch) return modeChanged();
    targetSize = source.width + '×' + source.height;
    if (mode === 'windows') {
      const granted = await chrome.permissions.contains(nativePermission);
      if (epoch !== modeEpoch) return modeChanged();
      if (!granted) {
        throw new Error('「設定・使い方」でWindows連携を選び直し、Chromeの接続許可を確認してください。');
      }
      await badge('STOP','Windows撮影ホストに接続中です。',{
        heading:'Windows連携の準備中',
        cause:'撮影キーを使えるように、Windows撮影ホストに接続しています。',
        steps:['拡張アイコンが「ACT」になったら撮影キーを押します。','しばらく待っても変わらない場合は、Windowsの連携設定ツールで登録を確認し、動画を固定し直してください。']
      });
      if (epoch !== modeEpoch) return modeChanged();
      connectHost();
    } else {
      const shortcut = (await chrome.commands.getAll()).find(c=>c.name==='capture-frame')?.shortcut;
      const granted = await chrome.permissions.contains({permissions:['downloads']});
      if (epoch !== modeEpoch) return modeChanged();
      if (!granted) await badge('ERR','拡張のオプションでChromeダウンロードを許可してください。');
      else if (!shortcut) await badge('STOP','Chrome内の撮影キーが未設定です。',unassignedShortcut);
      else await badge('SET','拡張単体: ' + targetSize + '。撮影キー: ' + shortcut);
    }
    await chrome.storage.session.remove('repinNotice');
    return {ok:true,size:targetSize};
  } catch (error) {
    if (epoch !== modeEpoch) return modeChanged();
    disconnectNativeHost();
    await chrome.storage.session.remove('target');
    await badge('ERR', error.message);
    return {error:error.message};
  }
}

chrome.action.onClicked.addListener(pinVideo);

async function releaseTarget(id, reason) {
  const {target} = await chrome.storage.session.get('target');
  if (target?.id !== id) return;
  disconnectNativeHost();
  await Promise.all([
    chrome.storage.session.set({repinNotice:reason}),
    chrome.storage.session.remove('target'),
    badge('STOP', reason === 'navigated' ? 'ページが移動しました。撮影対象を再選択してください。'
      : '撮影対象を閉じました。撮影対象を再選択してください。')
  ]);
}

chrome.tabs.onUpdated.addListener((id, change) => {
  if (change.status !== 'loading' && change.url === undefined) return;
  return releaseTarget(id,'navigated');
});

chrome.tabs.onRemoved.addListener(id => releaseTarget(id,'closed'));


let targetSize = '';
let capturing = false;
async function readCapturedFrame() {
  const grantEpoch = zaikoEpoch;
  const {target} = await chrome.storage.session.get('target');
  if (!target) throw new Error('撮影対象を固定してください。');
  const tab = await chrome.tabs.get(target.id);
  if (tab.url && (!supportedPage(tab.url) || tab.url !== target.url)) throw new Error('撮影対象を再選択してください。');
  const win = await chrome.windows.get(tab.windowId);
  if (win.state === 'minimized') throw new Error(minimizedWindow);
  const [active] = await chrome.tabs.query({active:true,windowId:tab.windowId});
  if (!eligible(tab,active)) throw new Error(win.state && active?.windowId === tab.windowId ? hiddenTab : uncertainVisibility);
  const result = target.embed ? await captureZaikoFrame(target) : await runOnTab(tab.id,[target.url,target.token]);
  if (!result || result.error) throw new Error(result?.error ?? 'フレームを取得できませんでした。');
  return {image:result,target,grantEpoch};
}

let modeChange = false, modeEpoch = 0;
const modeChanged = () => ({error:'撮影モードが切り替わりました。動画を固定し直してください。'});

async function changeMode(mode) {
  if (mode !== 'windows' && mode !== 'standalone') return {error:'撮影モードが正しくありません。'};
  if (modeChange) return {error:'別の画面で撮影モードを切り替えています。'};
  modeChange = true;
  try {
    if (mode === 'windows' && !await chrome.permissions.contains(nativePermission)) {
      return {error:'Windows連携は許可されていません。'};
    }
    ++modeEpoch;
    disconnectNativeHost();
    await chrome.storage.session.remove('target');
    targetSize = '';
    await chrome.storage.local.set({captureMode:mode});
    let warning;
    if (mode === 'standalone') {
      try {
        await chrome.permissions.remove(nativePermission);
        if (await chrome.permissions.contains(nativePermission)) throw new Error();
      } catch {
        warning = '拡張単体に設定しましたが、Windows連携の許可を取り消せませんでした。動画を固定し直してください。';
      }
    }
    await badge('STOP', '撮影モードを変更しました。動画を固定し直してください。');
    if (mode === 'windows' && typeof chrome.runtime.connectNative !== 'function') {
      warning = 'Windows連携に設定しましたが、Chromeの接続機能がまだ利用できません。Chromeを再起動し、動画を固定してください。';
    }
    return {ok:true,warning};
  } finally {
    modeChange = false;
  }
}

chrome.permissions.onRemoved.addListener(({permissions,origins}) => {
  if (origins?.includes(zaikoPermission.origins[0])) invalidateZaiko();
  if (permissions?.includes('downloads')) {
    void (async () => {
      if (await captureMode() === 'standalone' && !await chrome.permissions.contains({permissions:['downloads']}))
        await badge('ERR','拡張のオプションでChromeダウンロードを許可してください。');
    })().catch(()=>{});
  }
  if (!permissions?.includes('nativeMessaging') || modeChange) return;
  const epoch = modeEpoch;
  void (async () => {
    if (await captureMode() !== 'windows' || await chrome.permissions.contains(nativePermission) ||
        modeChange || epoch !== modeEpoch) return;
    disconnectNativeHost();
    await chrome.storage.session.remove('target');
    await badge('HOST', 'Windows連携の許可が取り消されました。設定を確認してください。');
  })().catch(()=>{});
});

async function captureStandalone() {
  if (modeChange) return modeChanged();
  const epoch = modeEpoch;
  if (capturing) return {error:'前の撮影が処理中です。'};
  if (await captureMode() !== 'standalone') return {error:'Windows側に設定した撮影キーを使ってください。'};
  if (capturing) return {error:'前の撮影が処理中です。'};
  capturing = true;
  try {
    if (await captureMode() !== 'standalone') return;
    if (!await chrome.permissions.contains({permissions:['downloads']})) {
      throw new Error('拡張のオプションでChromeダウンロードを許可してください。');
    }
    if (!chrome.downloads) throw new Error('Chromeの保存は許可済みですが、保存機能が利用できません。Chromeを再起動してください。');
    if (epoch !== modeEpoch) return modeChanged();
    if (await hasPendingChromeDownload()) return {error:'前の画像を保存中です。完了してからもう一度撮影してください。'};
    const result = await readCapturedFrame();
    if (await captureMode() !== 'standalone' || epoch !== modeEpoch) return modeChanged();
    await saveChromePng(result.image,epoch,result);
    return {ok:true};
  } catch (error) {
    const {target,repinNotice} = await chrome.storage.session.get(['target','repinNotice']);
    if (await captureMode() === 'standalone' && epoch === modeEpoch) {
      if (target || error.message !== '撮影対象を固定してください。') await badge('ERR',error.message);
      else if (!repinNotice) await noTarget();
    }
    return {error:error.message};
  } finally { capturing = false; }
}

chrome.commands.onCommand.addListener(name => {
  if (name === 'capture-frame') return captureStandalone();
});

chrome.runtime.onMessage.addListener((message,sender,reply) => {
  if (sender.id !== chrome.runtime.id) return;
  if (message?.type === 'streamSnapZaikoCandidate') {
    void bindZaikoDocument(message,sender).catch(()=>{});
    return;
  }
  if (sender.url === chrome.runtime.getURL('options.html') && message?.type === 'set-capture-mode') {
    void changeMode(message.mode).then(reply,()=>reply({error:'撮影モードを保存できませんでした。'}));
    return true;
  }
  if (sender.url !== chrome.runtime.getURL('popup.html')) return;
  const task = message?.type === 'pin-current' ? chrome.tabs.get(message.tabId).then(pinVideo)
    : message?.type === 'capture-now' ? captureStandalone()
    : message?.type === 'windows-details' ? captureMode().then(mode=>mode === 'windows' ? hostDetails() : {}) : null;
  if (!task) return;
  void task.then(reply,()=>reply({error:'対象タブを確認できません。'}));
  return true;
});