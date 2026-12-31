chrome.runtime.onMessage.addListener((message,sender,reply) => {
  if (message?.recipient !== 'stream-snap-blob' || sender.id !== chrome.runtime.id || sender.tab) return;
  try {
    const {png} = message;
    if (typeof png !== 'string' || png.length > 48 * 1024 * 1024 || !png.startsWith('iVBORw0KGg')) throw new Error();
    let bytes;
    if (Uint8Array.fromBase64) bytes = Uint8Array.fromBase64(png);
    else {
      const chars = atob(png);
      bytes = new Uint8Array(chars.length);
      for (let i=0;i<chars.length;i++) bytes[i] = chars.charCodeAt(i);
    }
    if (bytes.length < 24 || ![137,80,78,71,13,10,26,10].every((byte,i)=>bytes[i]===byte)) throw new Error();
    const image = new Blob([bytes],{type:'image/png'});
    reply({url:URL.createObjectURL(image)});
  } catch { reply({error:'PNGを変換できませんでした。'}); }
});