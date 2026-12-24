import subprocess,os; NK=os.path.abspath('nk2.exe')
def w(n,L,N): open('seq/%s.txt'%n,'w').write('\n'.join('%d %d %d'%x for x in L)+'\n'); open('seq/%s.len'%n,'w').write(str(N)); subprocess.run([NK,'seq/%s.txt'%n,str(N),'seq/%s.nk'%n,'seq/%s.log'%n])
for ch in range(1,9):
    L=[]
    for t,i in ((2000,1),(14000,4),(26000,13),(38000,8)): L+=[(t,0x30+ch,i<<4|2),(t,0x10+ch,34),(t,0x20+ch,0x17),(t+8000,0x20+ch,0x07)]
    w('chan%d'%ch,L,50000)
