for (const [selector,url] of [
  ['#shortcuts-link','chrome://extensions/shortcuts'],
  ['#downloads-link','chrome://settings/downloads']
]) {
  document.querySelector(selector).addEventListener('click',async event => {
    event.preventDefault();
    const message = document.querySelector('#settings-link-status');
    try { await chrome.tabs.create({url}); message.textContent = ''; }
    catch { message.textContent = '開けない場合はChromeのアドレス欄に ' + url + ' を貼り付けてください。'; }
  });
}

const access = {origins:['https://live.zaiko.services/*']};
const id = 'stream-snap-zaiko';
const status = document.querySelector('#status');
const allow = document.querySelector('#allow');
const remove = document.querySelector('#remove');

async function refresh(message) {
  const granted = await chrome.permissions.contains(access);
  const scripts = await chrome.scripting.getRegisteredContentScripts({ids:[id]});
  allow.disabled = granted && scripts.length === 1;
  remove.disabled = !granted;
  status.textContent = message || (allow.disabled
    ? '許可済みです。ZAIKOの再生ページを再読み込みし、再生中に拡張のアイコンを押してください。'
    : granted ? '許可済みです。ボタンを押してプレーヤー設定を有効にしてください。'
    : '未許可です。埋め込みプレーヤーにはアクセスしません。');
}

allow.addEventListener('click',async () => {
  try {
    // Chrome only grants a new optional origin in a direct user gesture.
    if (!await chrome.permissions.request(access)) {
      await refresh('許可されませんでした。ほかのサイトの設定は変わりません。');
      return;
    }
    const scripts = await chrome.scripting.getRegisteredContentScripts({ids:[id]});
    if (!scripts.length) {
      await chrome.scripting.registerContentScripts([{
        id,matches:access.origins,allFrames:true,js:['video.js','zaiko-frame.js'],runAt:'document_idle',persistAcrossSessions:true
      }]);
    }
    await refresh();
  } catch {
    await refresh('許可の設定を完了できませんでした。もう一度お試しください。');
  }
});
remove.addEventListener('click',async () => {
  try {
    await chrome.permissions.remove(access);
    const scripts = await chrome.scripting.getRegisteredContentScripts({ids:[id]});
    if (scripts.length) await chrome.scripting.unregisterContentScripts({ids:[id]});
    await refresh('許可を取り消しました。従来の撮影設定は維持されます。');
  } catch { await refresh('許可の取り消しを確認できませんでした。'); }
});
void refresh().catch(()=>{status.textContent='Chromeの許可状態を取得できませんでした。';});

const modeForm = document.querySelector('#mode-form');
const modeStatus = document.querySelector('#mode-status');
const modeControls = document.querySelector('#mode-controls');
const downloadStatus = document.querySelector('#download-status');
const allowDownloads = document.querySelector('#allow-downloads');
const downloadPermission = {permissions:['downloads']};
const nativePermission = {permissions:['nativeMessaging']};
const extensionId = document.querySelector('#extension-id');
const copyId = document.querySelector('#copy-extension-id');
const copyStatus = document.querySelector('#copy-status');
extensionId.value = chrome.runtime.id;
copyId.addEventListener('click',async () => {
  try {
    await navigator.clipboard.writeText(chrome.runtime.id);
    copyStatus.textContent = '拡張機能IDをコピーしました。';
  } catch {
    extensionId.focus();
    extensionId.select();
    copyStatus.textContent = '選択したIDを手動でコピーしてください。';
  }
});
async function updateModes(message) {
  const {captureMode} = await chrome.storage.local.get('captureMode');
  const windows = captureMode === 'windows';
  const nativeGranted = windows && await chrome.permissions.contains(nativePermission);
  modeForm.elements.captureMode.value = windows ? 'windows' : 'standalone';
  modeControls.disabled = false;
  modeStatus.textContent = message || (windows && !nativeGranted
    ? 'Windows連携は未許可です。「選んだモードを保存」を押し、Chromeの接続許可を確認してください。'
    : '現在のモード: ' + (windows ? 'Windows連携' : 'Chrome拡張単体'));
  const downloads = await chrome.permissions.contains(downloadPermission);
  allowDownloads.disabled = windows || downloads;
  downloadStatus.textContent = windows ? 'Windows連携ではChromeの保存許可は不要です。'
    : downloads ? 'Chromeダウンロードを許可済みです。'
    : '拡張単体で保存するには、Chromeダウンロードを一度許可してください。';
}
modeForm.addEventListener('submit', async event => {
  event.preventDefault();
  const value = modeForm.elements.captureMode.value;
  if (modeControls.disabled || (value !== 'standalone' && value !== 'windows')) return;
  modeControls.disabled = true;
  try {
    if (value === 'windows' && !await chrome.permissions.request(nativePermission)) {
      await updateModes('Windows連携は許可されませんでした。撮影モードは変更していません。');
      return;
    }
    modeStatus.textContent = '撮影モードを切り替えています…';
    const result = await chrome.runtime.sendMessage({type:'set-capture-mode',mode:value});
    await updateModes(result?.error || result?.warning || (result?.ok
      ? (value === 'windows' ? 'Windows連携' : 'Chrome拡張単体') + 'に切り替えました。動画のタブで撮影対象を固定してください。'
      : '撮影モードを保存できませんでした。'));
  } catch { modeStatus.textContent = '撮影モードを保存できませんでした。'; }
  finally { modeControls.disabled = false; }
});
allowDownloads.addEventListener('click',async()=>{
  try {
    const allowed = await chrome.permissions.request(downloadPermission);
    await updateModes(allowed ? '保存を許可しました。動画のタブに戻って撮影対象を固定してください。'
                              : '保存は許可されませんでした。');
  } catch { downloadStatus.textContent = '保存の許可を確認できませんでした。'; }
});
void updateModes().catch(()=>{modeStatus.textContent='設定を読み込めませんでした。';});