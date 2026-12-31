(() => {
  if (location.origin !== 'https://live.zaiko.services' || window === window.top) return;
  let bound;
  function inFrame(path) {
    if (!Array.isArray(path) || !path.length) return false;
    let frame = window.top;
    for (const index of path) {
      if (!Number.isSafeInteger(index) || index < 0 || !frame?.frames[index]) return false;
      frame = frame.frames[index];
    }
    return frame === window;
  }
  window.addEventListener('message',event => {
    if ((event.source !== window.parent && event.source !== window.top) ||
        !/^https:\/\//.test(event.origin) ||
        !/^[a-f0-9-]{36}$/.test(event.data?.streamSnapProbe ?? '')) return;
    void chrome.runtime.sendMessage({type:'streamSnapZaikoCandidate',nonce:event.data.streamSnapProbe}).catch(()=>{});
  });
  chrome.runtime.onMessage.addListener((msg,sender,reply) => {
    if (sender.id !== chrome.runtime.id) return;
    if (msg?.type === 'streamSnapZaikoPin') {
      if (!inFrame(msg.path)) { reply({matched:false}); return; }
      void videoOnPage(null).then(result => {
        if (!inFrame(msg.path)) { reply({matched:false}); return; }
        bound = typeof result.token === 'string' ? {token:result.token,url:location.href} : undefined;
        reply({matched:true,token:result.token,width:result.width,height:result.height,
          error:result.error ?? (!bound ? '埋め込み枠に撮影できる動画がありません。' : undefined)});
      },()=>reply({matched:true,error:'埋め込み動画を選択できませんでした。'}));
      return true;
    }
    if (msg?.type !== 'streamSnapZaikoCapture') return;
    if (!bound || msg.token !== bound.token || !inFrame(msg.path)) {
      reply({error:'固定した埋め込み動画が変わりました。再選択してください。'});
      return;
    }
    void videoOnPage(bound.url,bound.token).then(result => reply(inFrame(msg.path) ?
      result : {error:'固定した埋め込み枠が変わりました。再選択してください。'}),
      ()=>reply({error:'フレームを取得できませんでした。'}));
    return true;
  });
})();
