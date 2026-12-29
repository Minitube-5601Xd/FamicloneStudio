# How the sound programs of a VT369 dump add their 4 voices.   python -I mixers.py 240in1ar.zip [folder for the programs]
import zipfile,sys,re,collections
f=zipfile.ZipFile(sys.argv[1]); b=f.read(f.infolist()[0]); h=lambda s:bytes.fromhex(s.replace(' ',''))
irq='8d0321 48 c2 d2 7a 48 08'
print('starts of the sound CPU ($4162)',b.count(h('8d6241')))
for n,s in (('16 bits x2, both bytes','0ee418 2ee218 2ee018 ade218 0a 2ee018 ade018 2908'),('the same with $1840-$1842','8d0028 8e0128 8d0228 8e0328'),('  and in another order','8d0028 8d0228 8e0128 8e0328'),
            ('programs that clear the 4 results in each tick',irq+'a900 8d2018 8d2118 8d2218 8d2318'),("programs that don't",irq+'ad4c18')): print(f'{b.count(h(s)):4} {n}')
t=collections.Counter()
for x,y in (('fd48','fc48'),('3b48','3f48'),('a04f','a14f')):
    for m in re.finditer(b'\x8d'+re.escape(h(x)),b):
        w=b[m.start()-12:m.start()+16]; l=re.search(rb'\xa9(.)\x8d'+re.escape(h(x)),w,re.S); u=re.search(rb'\xa9(.)\x8d'+re.escape(h(y)),w,re.S); t[(u[1][0]<<8|l[1][0]) if l and u else None]+=1
for v,n in t.most_common(): print(f'{n:4} timers', f'${v:04X}, {65536-v} clocks, {10738636/(65536-v):.0f} Hz' if v else 'that are not a constant')
if len(sys.argv)>2:
    for n,o in (('w1',0x8765c2),('w2',0x7ff1a),('w3',0xa363a4)): open(f'{sys.argv[2]}/{n}.bin','wb').write(b[o-0x900:o+0x900])
