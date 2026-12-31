const assert=require('node:assert/strict');
const {spawnSync}=require('node:child_process');
const result=spawnSync(process.argv[2], ['--check-live-settings'], {windowsHide:true,timeout:8000});
assert.equal(result.status,0, result.error?.message || result.stdout.toString());
assert.equal(result.stdout.readUInt32LE(0),result.stdout.length-4);
assert.deepEqual(JSON.parse(result.stdout.subarray(4)), {
  type:'liveSettings',started:true,conflict:true,failedWrite:true,changed:true,sameChord:true,previousReleased:true
});
console.log('Windows OS: live change, conflict, write rollback, equivalent chord and released key passed');