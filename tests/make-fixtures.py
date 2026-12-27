import struct, wave, pathlib
import sys
p=pathlib.Path(sys.argv[1])
p.mkdir(exist_ok=False)
with wave.open(str(p/'silent.wav'),'wb') as f:
    f.setnchannels(1);f.setsampwidth(2);f.setframerate(44100);f.writeframes(b'\0'*(44100*4*2))
def chunk(tag,b):return tag+struct.pack('<I',len(b))+b+(b'\0' if len(b)%2 else b'')
def listing(tag,b):return chunk(b'LIST',tag+b)
w,h,fps,n=160,96,12,36
sz=w*h*3
avih=struct.pack('<14I',1000000//fps,sz*fps,0,16,n,0,1,sz,w,h,0,0,0,0)
strh=struct.pack('<4s4sIHHIIIIIIIIhhhh',b'vids',b'DIB ',0,0,0,0,1,fps,0,n,sz,0xffffffff,0,0,0,w,h)
strf=struct.pack('<IiiHHIIiiII',40,w,h,1,24,0,sz,0,0,0,0)
header=listing(b'hdrl',chunk(b'avih',avih)+listing(b'strl',chunk(b'strh',strh)+chunk(b'strf',strf)))
frames=[];index=[];offset=4
for i in range(n):
    payload=bytes([180 if i%2 else 50,80,40])*(w*h)
    c=chunk(b'00db',payload);frames.append(c);index.append(struct.pack('<4sIII',b'00db',16,offset,len(payload)));offset+=len(c)
body=b'AVI '+header+listing(b'movi',b''.join(frames))+chunk(b'idx1',b''.join(index))
(p/'color-bars.avi').write_bytes(b'RIFF'+struct.pack('<I',len(body))+body)
