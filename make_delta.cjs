// Node 18+. Generate copy/literal instructions for the final PCK, never for executables.
const fs=require('fs'), path=require('path'), crypto=require('crypto'), zlib=require('zlib');
const read=p=>fs.readFileSync(p), sha=b=>crypto.createHash('sha256').update(b).digest('hex');
const stage=path.resolve(process.argv[2]), root=path.dirname(stage);
const manifest=p=>JSON.parse(read(path.join(p,'release_manifest.json')).toString().replace(/^\uFEFF/,''));
const pack=p=>read(path.join(p,'patch_root/patches/patch.pck'));
function entries(b){
  if(b.toString('ascii',0,4)!=='GDPC') throw Error('PCK');
  const base=Number(b.readBigUInt64LE(24)), dir=Number(b.readBigUInt64LE(32));
  let p=dir+4, files=[];
  for(let n=b.readUInt32LE(dir);n--;){
    const len=b.readUInt32LE(p);p+=4;
    const key=b.toString('utf8',p,p+len);p+=len;
    const start=base+Number(b.readBigUInt64LE(p)), size=Number(b.readBigUInt64LE(p+8));p+=36;
    if(start+size>dir) throw Error('invalid entry');
    if(size) files.push({key,start,size});
  }
  files.push({key:'directory',start:dir,size:b.length-dir});
  return files.sort((a,b)=>a.start-b.start);
}
function encode(old,b){
  const index=new Map(entries(old).map(e=>[e.key,e]));
  const spans=[];
  function emit(off,size,pos){
    if(!size)return;
    const last=spans.at(-1);
    if(last && (off<0?last.off<0:last.off>=0 && last.off+last.size===off)) last.size+=size;
    else spans.push({off,size,pos});
  }
  let at=0;
  for(const e of entries(b)){
    const a=index.get(e.key), start=e.start, end=start+e.size;
    if(start<at)throw Error('overlap');
    emit(-1,start-at,at);
    let head=0,tail=0;
    if(a){
      const n=Math.min(a.size,e.size);
      if(a.size===e.size && b.subarray(start,end).equals(old.subarray(a.start,a.start+n)))head=n;
      else {
        while(head<n && b[start+head]===old[a.start+head])head++;
        while(tail<n-head && b[end-tail-1]===old[a.start+a.size-tail-1])tail++;
      }
      emit(a.start,head,start);
    }
    emit(-1,e.size-head-tail,start+head);
    if(tail)emit(a.start+a.size-tail,tail,end-tail);
    at=end;
  }
  const out=[Buffer.from('LBD1')];
  for(const {off,size,pos} of spans){
    const h=Buffer.alloc(8);h.writeInt32LE(off);h.writeInt32LE(size,4);out.push(h);
    if(off<0)out.push(b.subarray(pos,pos+size));
    else if(!old.subarray(off,off+size).equals(b.subarray(pos,pos+size)))throw Error('copy');
  }
  return zlib.gzipSync(Buffer.concat(out),{level:9});
}
const m=manifest(stage),target=pack(stage);
m.pck_sha256=sha(target);m.pck_size=target.length;m.patch_size=fs.statSync(path.join(stage,m.patch_asset)).size;m.deltas=[];
const versions=fs.readdirSync(root).filter(v=>/^v\d+\.\d+\.\d+$/.test(v)&&v.localeCompare(m.version,'en',{numeric:true})<0).sort((a,b)=>b.localeCompare(a,'en',{numeric:true})).slice(0,6);
for(const v of versions){
  const src=path.join(root,v);
  if(!fs.existsSync(path.join(src,'patch_root/patches/patch.pck')))continue;
  const prev=manifest(src);
  if(prev.base_version!==m.base_version || prev.runtime_version!==m.runtime_version)continue;
  const old=pack(src),data=encode(old,target),asset='delta-'+v+'.gz';
  if(data.length>=m.patch_size*0.9)continue;
  fs.writeFileSync(path.join(stage,asset),data);
  m.deltas.push({from:v,asset,bytes:data.length,sha256:sha(data),source_sha256:sha(old)});
  console.log(v,data.length);
}
fs.writeFileSync(path.join(stage,'release_manifest.json'),JSON.stringify(m,null,2));
