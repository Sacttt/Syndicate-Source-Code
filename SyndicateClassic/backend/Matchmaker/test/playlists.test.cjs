const test=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const os=require('node:os');
const path=require('node:path');
const playlists=require('../playlists.cjs');

test('remote tickets preserve the host active game port',()=>{
 const runtime=fs.mkdtempSync(path.join(os.tmpdir(),'syndicate-playlist-'));
 try{
  fs.writeFileSync(path.join(runtime,'active-build.json'),JSON.stringify({Build:'1.8.2'}));
  const id='a'.repeat(32);
  const ticket=playlists.reserveRemote('solo','account-id','192.168.1.20',id,runtime,'1.8.2',7778);
  assert.equal(ticket.serverPort,7778);
  assert.equal(playlists.readTicket(id,runtime).serverPort,7778);
 }finally{fs.rmSync(runtime,{recursive:true,force:true});}
});

test('remote ticket rejects invalid host ports',()=>{
 const runtime=fs.mkdtempSync(path.join(os.tmpdir(),'syndicate-playlist-'));
 try{
  fs.writeFileSync(path.join(runtime,'active-build.json'),JSON.stringify({Build:'1.8.2'}));
  assert.throws(()=>playlists.reserveRemote('solo','account-id','192.168.1.20','b'.repeat(32),runtime,'1.8.2',7776),/Invalid remote playlist response/);
 }finally{fs.rmSync(runtime,{recursive:true,force:true});}
});
