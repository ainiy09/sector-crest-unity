#!/usr/bin/env python3
"""Independent static verification of GLB delivery files; Blender pose tests are separate."""
import argparse, collections, hashlib, json, pathlib, struct, sys
import numpy as np
DT={5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'}
NC={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT2':4,'MAT3':9,'MAT4':16}

def check(p):
    data=p.read_bytes(); errors=[]; warnings=[]
    def requirement(ok,label):
        if not ok: errors.append(label)
    magic,version,length=struct.unpack_from('<4sII',data)
    requirement(magic==b'glTF' and version==2 and length==len(data),'invalid header')
    jsonsize,tag=struct.unpack_from('<I4s',data,12)
    requirement(tag==b'JSON','first chunk is not JSON')
    doc=json.loads(data[20:20+jsonsize]); off=20+jsonsize; bin=b''
    while off<len(data):
        size,tag=struct.unpack_from('<I4s',data,off); off+=8
        requirement(off+size<=len(data),'truncated chunk')
        if tag==b'BIN\0': bin=data[off:off+size]
        off+=size
    requirement(off==len(data),'invalid chunk boundary')
    views=doc.get('bufferViews',[]); acc=doc.get('accessors',[]); nodes=doc.get('nodes',[])
    for i,b in enumerate(doc.get('buffers',[])):
        if 'uri' not in b: requirement(b.get('byteLength',0)<=len(bin),f'buffer {i} bounds')
        else: warnings.append(f'external buffer {i}: {b["uri"]}')
    for i,v in enumerate(views):
        if v['buffer']==0:
            requirement(v.get('byteOffset',0)+v['byteLength']<=len(bin),f'bufferView {i} bounds')
    def array(i):
        a=acc[i]
        if 'bufferView' not in a or a.get('sparse'): return None
        v=views[a['bufferView']]; dt=np.dtype(DT[a['componentType']]); nc=NC[a['type']]
        if v['buffer']!=0:return None
        start=v.get('byteOffset',0)+a.get('byteOffset',0)
        stride=v.get('byteStride',dt.itemsize*nc)
        if a['count']<1 or start+(a['count']-1)*stride+nc*dt.itemsize>v.get('byteOffset',0)+v['byteLength']: raise ValueError(f'accessor {i} outside bufferView')
        return np.ndarray((a['count'],nc),dtype=dt,buffer=bin,offset=start,strides=(stride,dt.itemsize))
    for i,a in enumerate(acc):
        try:
            v=array(i)
            if v is not None and a['componentType']==5126: requirement(np.isfinite(v).all(),f'accessor {i} contains invalid float')
        except Exception as e: errors.append(f'accessor {i}: {e}')
    for i,n in enumerate(nodes):
        for j in n.get('children',[]):requirement(0<=j<len(nodes),f'node {i} child {j}')
    for i,s in enumerate(doc.get('skins',[])):
        joints=s.get('joints',[])
        requirement(len(joints)==len(set(joints)) and all(0<=j<len(nodes) for j in joints),f'skin {i} invalid joints')
        if 'inverseBindMatrices' in s:
            a=acc[s['inverseBindMatrices']]
            requirement(a['type']=='MAT4' and a['count']==len(joints),f'skin {i} bind count mismatch')
    clip_info=[]
    names=collections.Counter()
    for i,anim in enumerate(doc.get('animations',[])):
        name=anim.get('name',str(i)); names[name]+=1; samplers=anim['samplers']; max_t=0.
        for j,s in enumerate(samplers):
            try:
                inp=array(s['input']); out=array(s['output'])
                if inp is None or out is None: warnings.append(f'{name} sampler {j} sparse or external');continue
                requirement(inp.shape[1]==1 and np.all(np.diff(inp[:,0])>0),f'{name} sampler {j} times not strictly increasing')
                max_t=max(max_t,float(inp[-1,0]))
            except Exception as e:errors.append(f'{name} sampler {j}: {e}')
        bindings=set()
        for ch in anim['channels']:
            try:
                target=ch['target']; node=target['node']; path=target['path']
                requirement(0<=node<len(nodes),f'{name} invalid target node')
                requirement((node,path) not in bindings,f'{name} duplicates channel {(node,path)}')
                bindings.add((node,path))
                s=samplers[ch['sampler']]; a=acc[s['input']]; b=acc[s['output']]
                if path!='weights':
                    requirement(b['type']==('VEC4' if path=='rotation' else 'VEC3'),f'{name} {path} wrong shape')
                    requirement(b['count']==a['count']*(3 if s.get('interpolation')=='CUBICSPLINE' else 1),f'{name} {path} sample mismatch')
                if path=='rotation':
                    v=array(s['output'])
                    if v is not None:
                        if s.get('interpolation')=='CUBICSPLINE': v=v[1::3]
                        q=np.linalg.norm(v,axis=1)
                        requirement(np.max(np.abs(q-1))<.015,f'{name} invalid quaternion norm {np.max(np.abs(q-1)):.3g}')
            except Exception as e:errors.append(f'{name} channel: {e}')
        clip_info.append({'name':name,'channels':len(anim['channels']),'seconds':round(max_t,4)})
    for n,c in names.items(): require_unique=c==1; requirement(require_unique,f'duplicate clip name {n}')
    for i,im in enumerate(doc.get('images',[])):
        if im.get('uri') and not im['uri'].startswith('data:'): warnings.append(f'external image {i}: {im["uri"]}')
    return {'path':str(p),'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest(),
            'skin_joints':sum(len(s['joints']) for s in doc.get('skins',[])),
            'meshes':len(doc.get('meshes',[])),'clip_count':len(clip_info),'clips':clip_info,'errors':errors,'warnings':warnings}

if __name__=='__main__':
    a=argparse.ArgumentParser();a.add_argument('paths',nargs='+');a.add_argument('--json',required=True);args=a.parse_args()
    res=[]
    for f in args.paths:
        p=pathlib.Path(f)
        try:r=check(p)
        except Exception as e:r={'path':str(p),'errors':[str(e)]}
        res.append(r)
        print(f'{p.name}: {r.get("clip_count", "?")} clips, {len(r["errors"])} issues, {len(r.get("warnings",[]))} warnings',flush=True)
    pathlib.Path(args.json).write_text(json.dumps(res,ensure_ascii=False,indent=2))
    sys.exit(1 if any(x['errors'] for x in res) else 0)
