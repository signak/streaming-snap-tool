async function videoOnPage(expectedUrl, token = null, action = null) {
  const current = new URL(location.href);
  if (current.protocol !== 'https:' &&
      !(current.origin === 'http://127.0.0.1:8765' && current.pathname === '/fixture.html')) {
    return {error:'このページは撮影対象外です。'};
  }
  if (expectedUrl !== null && location.href !== expectedUrl) {
    return {error:'選択時と異なるページです。再選択してください。'};
  }

  function visible(element) {
    const style = (element.ownerDocument?.defaultView?.getComputedStyle ?? getComputedStyle)
      .call(element.ownerDocument?.defaultView ?? globalThis,element);
    return element.isConnected !== false && element.getClientRects().length > 0 &&
      style.visibility === 'visible' && style.opacity !== '0' &&
      (!element.checkVisibility || element.checkVisibility({checkOpacity:true,checkVisibilityCSS:true}));
  }

  const zaikoOrigin = 'https://live.zaiko.services';
  const isZaiko = frame => {
    try { return new URL(frame.src,location.href).origin === zaikoOrigin; }
    catch { return false; }
  };
  function framePath(chosen) {
    const path = [];
    let parent = window;
    for (const frame of [...chosen.frames.map(entry=>entry.frame),chosen.frame]) {
      const child = frame.contentWindow;
      if (!child) return null;
      let index = 0;
      while (index < parent.length && parent.frames[index] !== child) ++index;
      if (index === parent.length) return null;
      path.push(index);
      parent = child;
    }
    return path;
  }
  if (action?.type === 'embed-probe' || action?.type === 'embed-check') {
    const chosen = globalThis.streamSnapEmbeddedFrame;
    if (!chosen || chosen.url !== location.href || chosen.src !== chosen.frame.src ||
        !visible(chosen.frame) || !isZaiko(chosen.frame) ||
        chosen.frames.some(({frame,document:child})=>!visible(frame) || frame.contentDocument !== child)) {
      return {error:'固定した埋め込み枠が変更されました。再選択してください。'};
    }
    const path = framePath(chosen);
    if (!path) return {error:'埋め込み枠を特定できません。再選択してください。'};
    if (action.type === 'embed-probe') {
      chosen.nonce = action.nonce;
      chosen.path = path;
      chosen.frame.contentWindow.postMessage({streamSnapProbe:action.nonce},zaikoOrigin);
    } else if (chosen.nonce !== action.nonce || path.join() !== chosen.path.join()) {
      return {error:'埋め込み枠を再選択してください。'};
    }
    return {ok:true,path};
  }

  const changedSource = {error:'固定後に動画の再生元が変わりました。撮影対象を再選択してください。'};
  const sameSource = pin => pin && !pin.signal.aborted && pin.video.srcObject === pin.object &&
    pin.video.currentSrc === pin.source && !pin.video.mediaKeys;
  let video, frames, pin;
  if (expectedUrl === null) {
    globalThis.streamSnapPinnedVideo?.controller.abort();
    globalThis.streamSnapPinnedVideo = null;
    globalThis.streamSnapEmbeddedFrame = null;
    const embeds = [];
    const candidates = [];
    const blocked = new Set();
    const roots = [{root:document,frames:[]}];
    for (const {root,frames:ancestors} of roots) {
      for (const element of root.querySelectorAll('*')) {
        if (element.shadowRoot) roots.push({root:element.shadowRoot,frames:ancestors});
        if (element.localName === 'video' && visible(element)) candidates.push({video:element,frames:ancestors});
        if (element.localName !== 'iframe' || !visible(element)) continue;
        const child = element.contentDocument;
        if (child) {
          roots.push({root:child,frames:[...ancestors,{frame:element,document:child}]});
        } else {
          if (isZaiko(element)) embeds.push({frame:element,frames:ancestors,url:location.href,src:element.src});
          try {
            const host = new URL(element.src, location.href).hostname;
            if (host) blocked.add(host);
          } catch {}
          if (!blocked.size) blocked.add('ホスト名不明');
        }
      }
    }
    if (candidates.length === 0 && embeds.length === 1) {
      globalThis.streamSnapEmbeddedFrame = embeds[0];
      return {url:location.href,embedded:true};
    }
    if (candidates.length + embeds.length !== 1 || !candidates.length) {
      if (candidates.length + embeds.length > 1) return {error:'表示中の動画が複数あります。1つだけ表示して再選択してください。'};
      if (blocked.size) return {error:'この拡張が読めない埋め込み枠があります（' + [...blocked].slice(0,3).join('、') + '）。'};
      return {error:'表示中の動画を確認できません。'};
    }
    ({video,frames} = candidates[0]);
  } else {
    const pinned = globalThis.streamSnapPinnedVideo;
    if (!pinned || pinned.token !== token || !visible(pinned.video) ||
        pinned.frames.some(({frame,document:child}) => !visible(frame) || frame.contentDocument !== child)) {
      return {error:'固定した動画または埋め込み枠が変更されました。再選択してください。'};
    }
    if (!sameSource(pinned)) return changedSource;
    pin = pinned;
    ({video,frames} = pinned);
  }

  if (video.mediaKeys) return {error:'保護された動画は撮影しません。'};
  if (video.error || video.readyState < 2 || video.ended || !video.videoWidth || !video.videoHeight) {
    return {error:'撮影できる現在のフレームがありません。'};
  }
  const width = video.videoWidth, height = video.videoHeight;
  if (width > 3840 || height > 2160) return {error:'現在の試作は3840×2160までです。'};
  if (expectedUrl === null) {
    const object = video.srcObject, source = video.currentSrc;
    if (!object && !source) return {error:'動画の再生元を確認できません。'};
    const controller = new AbortController(), signal = controller.signal;
    const expire = () => controller.abort();
    for (const event of ['emptied','loadstart','encrypted']) video.addEventListener(event,expire,{signal});
    if (typeof object?.getTracks === 'function') {
      for (const event of ['addtrack','removetrack']) object.addEventListener(event,expire,{signal});
    }
    const token = crypto.randomUUID();
    globalThis.streamSnapPinnedVideo = {video,frames,token,source,object,controller,signal};
    return {url:location.href,width,height,token};
  }
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  try {
    const context = canvas.getContext('2d');
    context.drawImage(video, 0, 0, width, height);
    const png = await new Promise(resolve => canvas.toBlob(resolve, 'image/png'));
    if (!png) return {error: 'PNGを生成できませんでした。'};
    if (png.size > 36 * 1024 * 1024) return {error: 'PNGが試作のサイズ上限を超えました。'};
    const url = await new Promise((resolve,reject) => {
      const reader = new FileReader();
      reader.onload = () => resolve(reader.result);
      reader.onerror = () => reject(reader.error);
      reader.readAsDataURL(png);
    });
    if (!sameSource(pin) || globalThis.streamSnapPinnedVideo !== pin) return changedSource;
    return {width, height, png: url.slice('data:image/png;base64,'.length)};
  } catch (error) {
    return {error: error.name === 'SecurityError' ? 'ブラウザーが動画の読み出しを許可していません。' : 'PNGを生成できませんでした。'};
  }
}
