let host;
let readyKey = '', readyFolder = '', readyFailure = '';
const hostDetails = () => ({key:readyKey, folder:readyFolder});
function announceHostDetails() {
  void chrome.runtime.sendMessage?.({type:'windows-details-changed'}).catch(()=>{});
}
function clearHostDetails() {
  readyKey = readyFolder = readyFailure = '';
  announceHostDetails();
}
function disconnectNativeHost() {
  const previous = host;
  host = undefined;
  clearHostDetails();
  previous?.disconnect();
}
function connectHost() {
  if (host) {
    if (readyKey) void badge('ACT', '撮影キー: ' + readyKey + '。対象: ' + targetSize);
    else if (readyFailure) void badge('ERR', readyFailure);
    return;
  }
  if (typeof chrome.runtime.connectNative !== 'function') {
    throw new Error('Windows連携は許可済みですが、Chromeが接続機能を利用できない状態です。Chromeを再起動してから動画を固定してください。');
  }
  const port = chrome.runtime.connectNative(HOST_NAME);
  host = port;
  let hostError = '';
  port.onDisconnect.addListener(() => {
    const chromeError = chrome.runtime.lastError?.message;
    if (host !== port) return;
    host = undefined;
    clearHostDetails();
    const error = hostError || chromeError;
    void badge('HOST', error ? 'Windows撮影ホストに接続できません。Windowsホストの登録と拡張機能IDを確認してください。詳細: ' + error : 'Windows撮影ホストが切断されました。撮影対象を再選択してください。');
  });
  port.onMessage.addListener(message => {
    if (host !== port) return;
    if (message.type === 'ready') {
      hostError = readyFailure = '';
      readyKey = typeof message.key === 'string' ? message.key : '';
      readyFolder = typeof message.folder === 'string' ? message.folder : '';
      announceHostDetails();
      void badge('ACT', '撮影キー: ' + readyKey + '。対象: ' + targetSize);
    } else if (message.type === 'capture' && Number.isSafeInteger(message.id)) {
      void captureForHost(port, message.id);
    } else if (message.type === 'saved') {
      hostError = '';
      void badge('PNG', '保存しました: ' + message.name + ' (' + targetSize + ')');
    } else if (message.type === 'error') {
      hostError = typeof message.message === 'string' ? message.message : 'Windows側で撮影を開始できませんでした。';
      if (!readyKey) readyFailure = hostError;
      void badge('ERR', hostError);
    }
  });
}

async function captureForHost(port,id) {
  if (capturing) {
    port.postMessage({type:'captureError',id,message:'前の撮影が処理中です。'});
    return;
  }
  capturing = true;
  let reply;
  try {
    if (await captureMode() !== 'windows' || host !== port) return;
    const result = await readCapturedFrame();
    if (await captureMode() !== 'windows') return;
    await checkZaikoCapture(result);
    targetSize = result.image.width + '×' + result.image.height;
    reply = {type:'image',id,...result.image};
  } catch (error) {
    reply = {type:'captureError',id,message:String(error.message).slice(0,200)};
  } finally {
    capturing = false;
  }
  if (host === port) {
    try { port.postMessage(reply); }
    catch { await badge('ERR','PNGをWindows側へ送信できませんでした。'); }
  }
}

