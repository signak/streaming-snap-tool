const blobPage = 'blob-page.html';
let makeBlobPage;
let finalizing = false;

async function ensureBlobPage() {
  if (!makeBlobPage) {
    makeBlobPage = (async () => {
      const contexts = await chrome.runtime.getContexts({contextTypes:['OFFSCREEN_DOCUMENT'],
        documentUrls:[chrome.runtime.getURL(blobPage)]});
      if (!contexts.length) await chrome.offscreen.createDocument({
        url:blobPage,reasons:['BLOBS'],justification:'撮影PNGを一時的なローカルBlobにしてChromeのダウンロードに渡す'
      });
    })().finally(()=>{ makeBlobPage = undefined; });
  }
  await makeBlobPage;
}

async function releaseBlob() {
  const contexts = await chrome.runtime.getContexts({contextTypes:['OFFSCREEN_DOCUMENT'],
    documentUrls:[chrome.runtime.getURL(blobPage)]});
  if (contexts.length) await chrome.offscreen.closeDocument();
}

async function hasPendingChromeDownload() {
  const {chromeDownload} = await chrome.storage.session.get('chromeDownload');
  if (!chromeDownload) return false;
  const [item] = await chrome.downloads.search({id:chromeDownload.id});
  if (item?.state === 'in_progress') return true;
  await finishChromeDownload(chromeDownload.id,item?.state ?? 'interrupted');
  return finalizing;
}

async function finishChromeDownload(id,state) {
  if (state !== 'complete' && state !== 'interrupted') return;
  const {chromeDownload} = await chrome.storage.session.get('chromeDownload');
  if (chromeDownload?.id !== id || finalizing) return;
  finalizing = true;
  try {
    try { await releaseBlob(); }
    finally { await chrome.storage.session.remove('chromeDownload'); }
    if (await captureMode() === 'standalone') {
      const {target,repinNotice} = await chrome.storage.session.get(['target','repinNotice']);
      if (!target || repinNotice) return;
      if (state === 'complete') {
        const title = 'ダウンロードに保存しました: ' + chromeDownload.name + ' (' + chromeDownload.size + ')';
        const shortcut = (await chrome.commands.getAll()).find(c=>c.name==='capture-frame')?.shortcut;
        if (shortcut) await badge('PNG',title);
        else await badge('STOP',title + '。撮影キーは未設定です。',unassignedShortcut);
      } else await badge('ERR','ダウンロードが中断されました。Chromeのダウンロード一覧を確認してください。');
    }
  } finally { finalizing = false; }
}

function onChromeDownloadChanged(change) {
  if (change.state?.current) void finishChromeDownload(change.id,change.state.current).catch(()=>{});
}
function addDownloadListener() {
  const event = chrome.downloads?.onChanged;
  if (event && !event.hasListener(onChromeDownloadChanged)) event.addListener(onChromeDownloadChanged);
}
addDownloadListener();
chrome.permissions.onAdded.addListener(addDownloadListener);

async function saveChromePng({png,width,height},epoch,capture) {
  addDownloadListener();
  await ensureBlobPage();
  let id;
  try {
    const converted = await chrome.runtime.sendMessage({recipient:'stream-snap-blob',png});
    if (converted?.error || typeof converted?.url !== 'string' ||
        !converted.url.startsWith('blob:' + chrome.runtime.getURL(''))) {
      throw new Error('保存用のPNGを作成できませんでした。');
    }
    if (await captureMode() !== 'standalone' || epoch !== modeEpoch) {
      await releaseBlob();
      return;
    }
    const now = new Date().toISOString().replace(/[:.]/g,'-');
    const name = 'SnapedPictures/stream-' + now + '-' + crypto.randomUUID() + '.png';
    await badge('STOP','Chromeで保存中です。',{
      heading:'前の画像を保存中です',
      cause:'前の保存が終わるまで、次の撮影はできません。',
      steps:['保存先の確認画面が出ている場合は、保存先を選んで確定してください。','保存が終わってからもう一度撮影してください。']
    });
    await checkZaikoCapture(capture);
    if (epoch !== modeEpoch) throw new Error(modeChanged().error);
    id = await chrome.downloads.download({url:converted.url,filename:name,conflictAction:'uniquify',saveAs:false});
    await chrome.storage.session.set({chromeDownload:{id,name,size:width + '×' + height}});
    const [download] = await chrome.downloads.search({id});
    if (download?.state) await finishChromeDownload(id,download.state);
  } catch (error) {
    if (id === undefined) await releaseBlob();
    throw error;
  }
}