const el = selector => document.querySelector(selector);
const pin = el('#pin'), shoot = el('#shoot'), result = el('#result');

let tabId, windows = false, ready = false, detailsRequest = 0, targetChanged = false, issueRevision = 0, issueVisible = false;

function renderTarget(target) {
  ready = !!target;
  el('#target-details').hidden = !ready;
  el('#target-title').textContent = ready ? (target.title || 'タイトルなし') : '';
  shoot.disabled = windows || !ready;
}

let savedIssue, repinNotice;

function renderNotice() {
  if (savedIssue) { renderIssue(savedIssue); return; }
  if (ready) { renderIssue(null); return; }
  const noSelection = !repinNotice;
  renderIssue({
    heading:noSelection ? '撮影対象が未指定です' : '撮影対象の指定が外れました',
    cause:noSelection ? '撮影キーを使う前に、撮影対象を指定してください。' : repinNotice === 'closed' ? '撮影対象のタブが閉じられました。'
      : '撮影対象のタブでページが移動、または再読み込みされたため、固定を解除しました。',
    steps:[
      '撮影したい動画のタブを開き、動画を再生します。',
      '拡張アイコンをクリックし、「このタブの動画を撮影」を押して固定します。',
      windows ? '拡張アイコンが「ACT」になったら、Windows側で設定した撮影キーを押します。'
        : '「今すぐ撮影」かChromeで設定した撮影キーを使ってPNGを保存します。'
    ]
  });
}

function renderIssue(issue) {
  issueVisible = !!issue;
  el('#issue').hidden = !issueVisible;
  el('#issue-heading').textContent = issue?.heading || '撮影できません';
  el('#issue-cause').textContent = issue?.cause || '';
  el('#issue-causes').hidden = !issue?.causes?.length;
  el('#issue-cause-1').textContent = issue?.causes?.[0] || '';
  el('#issue-cause-2').textContent = issue?.causes?.[1] || '';
  const note = el('#issue-note');
  note.textContent = issue?.note || '';
  note.hidden = !note.textContent;
  for (let index = 0; index < 3; ++index) {
    const item = el('#issue-step-' + (index + 1));
    item.textContent = issue?.steps?.[index] || '';
    item.hidden = !item.textContent;
  }
  if (issueVisible) result.textContent = '';
}

function localIssue(cause) {
  renderIssue({cause,steps:[
    '撮影したい動画を表示し、固定し直してもう一度お試しください。',
    '同じ表示が続く場合は、拡張を再読み込みしてから動画を固定してください。'
  ]});
}

chrome.storage.onChanged.addListener((changes,area) => {
  if (area !== 'session') return;
  if (changes.captureIssue || changes.repinNotice) {
    ++issueRevision;
    if (changes.captureIssue) savedIssue = changes.captureIssue.newValue;
    if (changes.repinNotice) repinNotice = changes.repinNotice.newValue;
  }
  if (changes.target) {
    targetChanged = true;
    renderTarget(changes.target.newValue);
    if (!ready && (result.textContent || '').startsWith('固定')) result.textContent = '';
  }
  if (changes.captureIssue || changes.repinNotice || changes.target) renderNotice();
});

async function refreshWindowsDetails() {
  if (!windows) return;
  const request = ++detailsRequest;
  let details;
  try { details = await chrome.runtime.sendMessage({type:'windows-details'}); }
  catch { details = {}; }
  if (request !== detailsRequest) return;
  el('#windows-details').hidden = false;
  el('#windows-key').textContent = details?.key || '未取得（動画を固定すると接続します）';
  el('#windows-folder').textContent = details?.folder || '未取得（Windows側の設定で確認できます）';
}
chrome.runtime.onMessage.addListener((message,sender) => {
  if (sender.id === chrome.runtime.id && !sender.tab && message?.type === 'windows-details-changed')
    void refreshWindowsDetails();
});

async function init() {
  const started = issueRevision;
  const [{captureMode},{target,captureIssue,repinNotice:initialNotice},[tab],commands,downloadAllowed] = await Promise.all([
    chrome.storage.local.get('captureMode'),chrome.storage.session.get(['target','captureIssue','repinNotice']),
    chrome.tabs.query({active:true,currentWindow:true}),chrome.commands.getAll(),
    chrome.permissions.contains({permissions:['downloads']})
  ]);
  windows = captureMode === 'windows';
  tabId = tab?.id;
  if (!targetChanged) renderTarget(target);
  el('#mode').textContent = windows ? 'Windows連携' : 'Chrome拡張単体';
  const shortcut = commands.find(c=>c.name==='capture-frame')?.shortcut;
  el('#guide').textContent = windows ? '固定した動画は、Windows側で設定したキーで撮影できます。'
    : !downloadAllowed ? '初回は「設定・使い方」からChromeダウンロードを許可してください。'
    : '固定した動画は「今すぐ撮影」' + (shortcut ? 'または ' + shortcut : '') + ' で保存できます。';
  pin.disabled = !Number.isInteger(tabId);
  shoot.disabled = windows || !ready;
  if (started === issueRevision) { savedIssue = captureIssue; repinNotice = initialNotice; }
  renderNotice();
  if (ready && !issueVisible) result.textContent = '撮影対象を固定済み。';
  void refreshWindowsDetails();
}
pin.addEventListener('click',async()=> {
  pin.disabled = true;
  try {
    const r = await chrome.runtime.sendMessage({type:'pin-current',tabId});
    if (r?.ok && !issueVisible) result.textContent = '固定しました。再生解像度：' + r.size;
    else if (!r?.ok && !issueVisible) localIssue(r?.error ?? '動画を固定できませんでした。');
  } catch { localIssue('動画を固定できませんでした。'); }
  finally { pin.disabled = false; shoot.disabled = windows || !ready; }
});
shoot.addEventListener('click',async() => {
  shoot.disabled = true;
  result.textContent = '撮影中…';
  try {
    const r = await chrome.runtime.sendMessage({type:'capture-now'});
    if (r?.ok && !issueVisible) result.textContent = '保存を開始しました。完了はChromeのダウンロード一覧で確認できます。';
    else if (!r?.ok && !issueVisible) localIssue(r?.error ?? '保存を確認できませんでした。');
  } catch { localIssue('撮影を開始できませんでした。'); }
  finally { shoot.disabled = windows || !ready; }
});
el('#settings').addEventListener('click',()=>chrome.runtime.openOptionsPage());
void init().catch(()=>localIssue('ポップアップを開けませんでした。'));