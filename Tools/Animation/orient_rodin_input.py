"""Rotate unskinned source GLB 180 degrees about Y to meet Rodin +Z-forward input.
Mesh topology, UVs, embedded images and materials are unchanged. No bones are authored.
"""
import json,struct,hashlib
from pathlib import Path

def orient(source,destination):
 original=source.read_bytes();chunks=[];offset=12
 while offset<len(original):
  size,kind=struct.unpack_from('<II',original,offset);chunks.append([kind,bytearray(original[offset+8:offset+8+size])]);offset+=8+size
 doc=json.loads(chunks[0][1]);binary=next(data for kind,data in chunks if kind==0x004e4942)
 if doc.get('skins') or doc.get('animations'):raise ValueError('Use the original unskinned body, not a bound skeleton')
 for node in doc['nodes']:
  if any(k in node for k in ['matrix','rotation','translation','scale']):raise ValueError('Expected untransformed original body mesh')
 done=set()
 for mesh in doc['meshes']:
  for prim in mesh['primitives']:
   for attr in ['POSITION','NORMAL','TANGENT']:
    if attr not in prim['attributes']:continue
    index=prim['attributes'][attr]
    if index in done:continue
    done.add(index);a=doc['accessors'][index];v=doc['bufferViews'][a['bufferView']]
    assert a['componentType']==5126
    dim={'VEC3':3,'VEC4':4}[a['type']];start=v.get('byteOffset',0)+a.get('byteOffset',0);stride=v.get('byteStride',dim*4)
    for i in range(a['count']):
     for component in [0,2]:
      at=start+i*stride+component*4;value=struct.unpack_from('<f',binary,at)[0];struct.pack_into('<f',binary,at,-value)
    if 'min' in a:
     for component in [0,2]:a['min'][component],a['max'][component]=-a['max'][component],-a['min'][component]
 doc['asset']['generator']='Rodin original body; rigid +Z-forward orientation only'
 text=json.dumps(doc,separators=(',',':')).encode();text+=b' '*((-len(text))%4);chunks[0][1]=text
 output=b''.join(struct.pack('<II',len(data),kind)+data for kind,data in chunks)
 output=struct.pack('<III',0x46546c67,2,len(output)+12)+output;destination.write_bytes(output)
 return {'source':str(source),'destination':str(destination),'rotationYDegrees':180,'sourceSha256':hashlib.sha256(original).hexdigest(),'outputSha256':hashlib.sha256(output).hexdigest(),'geometryChange':'Rigid 180 degree Y rotation only; vertices and normals transformed together. Topology, UVs, images, materials unchanged. No skeleton or animation in input.'}

if __name__=='__main__':
 records=[]
 for role in ['Hero','Boss']:
  folder=Path('Assets/Wuxia/Editor/RodinParts')/role
  records.append(orient(folder/(role+'Body.glb'),folder/(role+'BodyForward.glb')))
 Path('Docs/WuxiaBossDuel/NativeLocomotion/InputOrientation.json').write_text(json.dumps(records,indent=2)+'\n')
