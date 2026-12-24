import sys,struct; sys.path.insert(0,sys.argv[1]); import subor
d=open(sys.argv[2],'rb').read()[16:]; M,info=subor.messages(d); L=[]
for i,f,o,a in M:
    if a==0xffff or a<0x8000 or f!='D6': continue
    fr,e=subor.parse(d,o,f)
    if fr: L.append((i,d[o:e]))
open(sys.argv[3],'wb').write(struct.pack('<i',len(L))+b''.join(struct.pack('<i',len(b))+b for i,b in L)); print(len(L),'messages',[k for k,(i,b) in enumerate(L) if i==18])
