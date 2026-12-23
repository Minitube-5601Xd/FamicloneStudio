// Tiny cycle-counting NES emulator to test the FamiStudio NSF / ROM exports.
// 6502 (all official opcodes, page crossing and branch cycles), DMC DMA (steals 4 cycles per byte), NSF 4KB banks,
// MMC5 8KB PRG banks, NMI. It doesn't make sound : it logs every write to the sound registers with its CPU cycle.
//   nesemu <in.nsf|in.nes> <out.log> <seconds> [song] [pal]
// Log records : int64 cycle, uint16 address, uint8 value, uint8 0.   Address 0 = start of a frame (play call or NMI),
// 1 = play routine returned (NSF).
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
typedef uint8_t u8; typedef uint16_t u16; typedef int64_t i64;
static u8 ram[0x800], ex[0x400], wram[0x2000], *rom; static int romsz, isnsf, bank[8], pal, npages;
static i64 cyc; static FILE *lg; static u8 A,X,Y,S,P; static u16 PC; static int vbl, nmi_on, nmi_req; static i64 bad; static int pad_sh, pad, songsel; static i64 nframes;
enum {C=1,Z=2,I=4,D=8,V=64,N=128};
static void rec(i64 c,int a,int v){ struct{i64 c;u16 a;u8 v,z;} r={c,(u16)a,(u8)v,0}; fwrite(&r,1,12,lg); }
// --- DMC ---
static const int PN[16]={428,380,340,320,286,254,226,214,190,160,142,128,106,84,72,54}, PP[16]={398,354,316,298,276,236,210,198,176,148,132,118,98,78,66,50};
static int d_per=428,d_addr,d_len,d_cur,d_left,d_loop,d_bits=8,d_have,d_buf,d_sil=1,d_sh,d_lvl; static i64 d_next=428; static i64 dma;
static u8 rd(u16 a);
static u8 rdp(u16 a){ // PRG
  if(isnsf) { i64 o=(i64)bank[(a>>12)&7]*4096+(a&4095); return o<romsz?rom[o]:0; }
  { int o=((bank[(a>>13)&3]&0x7f)%npages)*8192+(a&8191); return rom[o]; } }
static void d_fill(void){ if(!d_have&&d_left>0){ d_buf=rdp(d_cur); d_have=1; d_cur=d_cur==0xffff?0x8000:d_cur+1; d_left--; cyc+=4; dma+=4; if(!d_left&&d_loop){d_cur=0xc000+d_addr*64;d_left=d_len*16+1;} } }
static void d_run(void){ while(d_next<=cyc){ i64 t=d_next; d_next+=d_per;
  if(!d_sil){ int o=d_lvl; if(d_sh&1){if(d_lvl<=125)d_lvl+=2;}else if(d_lvl>=2)d_lvl-=2; if(o!=d_lvl)rec(t,0x4011|0x8000,d_lvl); } d_sh>>=1;
  if(--d_bits==0){ d_bits=8; if(d_have){d_sil=0;d_sh=d_buf;d_have=0;}else d_sil=1; d_fill(); } } }
static u8 rd(u16 a){
  if(a<0x2000) return ram[a&0x7ff];
  if(a>=0x8000) return rdp(a);
  if(a>=0x6000) return wram[a-0x6000];
  if(a>=0x5c00) return ex[a-0x5c00];
  if(a==0x2002){ u8 r=vbl?0x80:0; vbl=0; return r; }
  if(a==0x4015){ d_run(); return d_left>0?0x10:0; }
  if(a==0x4016){ u8 r=pad_sh&1; pad_sh>>=1; return 0x40|r; } // Right is pressed for a few frames to pick the song (ROMs).
  if(a==0x4017) return 0x40;
  return 0; }
static void wr(u16 a,u8 v){
  if(a==0x4016){ if(v&1){ pad=0; for(int i=0;i<songsel;i++) if(nframes>=60+i*20&&nframes<64+i*20) pad=0x80; pad_sh=pad; } return; }
  if(a<0x2000){ram[a&0x7ff]=v;return;}
  if(a>=0x5c00&&a<0x6000){ex[a-0x5c00]=v;return;}
  if(a>=0x6000&&a<0x8000){wram[a-0x6000]=v;return;}
  if(isnsf&&a>=0x5ff8&&a<=0x5fff){return;}
  if(a>=0x4000&&a<=0x4017&&a!=0x4014&&a!=0x4016){ d_run(); rec(cyc-1,a,v);
    if(a==0x4010){d_per=(pal?PP:PN)[v&15];d_loop=v>>6&1;} if(a==0x4011)d_lvl=v&127; if(a==0x4012)d_addr=v; if(a==0x4013)d_len=v;
    if(a==0x4015){ if(!(v&16))d_left=0; else if(d_left==0){d_cur=0xc000+d_addr*64;d_left=d_len*16+1;d_fill();} } return; }
  if(a==0x4014){cyc+=513;return;}
  if(a>=0x5000&&a<=0x5015){rec(cyc-1,a,v);return;}
  if(a>=0x5114&&a<=0x5117&&!isnsf){bank[a&3]=v;return;}
  if(a==0x2000){nmi_on=v>>7;return;}
  if(a>=0x8000)bad++; }
static void wrx(u16 a,u8 v){ if(isnsf&&a>=0x5ff8&&a<=0x5fff)bank[a&7]=v; else wr(a,v); }
#define F8 rd(PC++)
static void nz(u8 v){P=(P&~(N|Z))|(v&0x80)|(v?0:Z);}
static u16 ind(u8 z){return ram[z]|ram[(u8)(z+1)]<<8;}
static void push(u8 v){ram[0x100+S--]=v;} static u8 pop(void){return ram[0x100+(++S)];}
static void adc(u8 v){int r=A+v+(P&C);P=(P&~(C|V))|(r>255?C:0)|((~(A^v)&(A^r)&0x80)?V:0);A=r;nz(A);}
static void cmp(u8 r,u8 v){P=(P&~C)|(r>=v?C:0);nz(r-v);}
static void br(int c){int8_t o=F8;cyc+=2;if(c){u16 t=PC+o;cyc+=1+((t^PC)>>8?1:0);PC=t;}}
static u16 ea; static int px;
static void mode(int m){ u16 b; px=0; switch(m){
  case 0: ea=PC++;break; case 1: ea=F8;break; case 2: ea=(u8)(F8+X);break; case 3: ea=(u8)(F8+Y);break;
  case 4: ea=F8;ea|=F8<<8;break; case 5: b=F8;b|=F8<<8;ea=b+X;px=(b^ea)>>8?1:0;break; case 6: b=F8;b|=F8<<8;ea=b+Y;px=(b^ea)>>8?1:0;break;
  case 7: ea=ind(F8+X);break; case 8: b=ind(F8);ea=b+Y;px=(b^ea)>>8?1:0;break; } }
static const int rc[9]={2,3,4,4,4,4,4,6,5}, wc[9]={0,3,4,4,4,5,5,6,6}, mc[9]={0,5,6,0,6,7,0,0,0};
static void step(void){
  u8 op=F8; int cc=op&3, bb=op>>2&7, aa=op>>5; u8 v; static const int m1[8]={7,1,0,4,8,2,6,5};
  if(cc==1){ mode(m1[bb]); int m=m1[bb];
    if(aa==4){ cyc+=wc[m]; wrx(ea,A); return; }
    cyc+=rc[m]+px; v=rd(ea); switch(aa){case 0:A|=v;nz(A);break;case 1:A&=v;nz(A);break;case 2:A^=v;nz(A);break;case 3:adc(v);break;case 5:A=v;nz(A);break;case 6:cmp(A,v);break;case 7:adc(~v);break;} return; }
  switch(op){
    case 0x00: fprintf(stderr,"BRK at %04X cycle %lld\n",PC-1,(long long)cyc); exit(3);
    case 0xA2:case 0xA6:case 0xB6:case 0xAE:case 0xBE:{int m=op==0xA2?0:op==0xA6?1:op==0xB6?3:op==0xAE?4:6;mode(m);cyc+=rc[m]+px;X=rd(ea);nz(X);return;}
    case 0xA0:case 0xA4:case 0xB4:case 0xAC:case 0xBC:{int m=op==0xA0?0:op==0xA4?1:op==0xB4?2:op==0xAC?4:5;mode(m);cyc+=rc[m]+px;Y=rd(ea);nz(Y);return;}
    case 0x86:case 0x96:case 0x8E:{int m=op==0x86?1:op==0x96?3:4;mode(m);cyc+=wc[m];wrx(ea,X);return;}
    case 0x84:case 0x94:case 0x8C:{int m=op==0x84?1:op==0x94?2:4;mode(m);cyc+=wc[m];wrx(ea,Y);return;}
    case 0xE0:case 0xE4:case 0xEC:{int m=op==0xE0?0:op==0xE4?1:4;mode(m);cyc+=rc[m];cmp(X,rd(ea));return;}
    case 0xC0:case 0xC4:case 0xCC:{int m=op==0xC0?0:op==0xC4?1:4;mode(m);cyc+=rc[m];cmp(Y,rd(ea));return;}
    case 0x24:case 0x2C:{int m=op==0x24?1:4;mode(m);cyc+=rc[m];v=rd(ea);P=(P&~(N|V|Z))|(v&0xC0)|((A&v)?0:Z);return;}
    case 0x10:br(!(P&N));return;case 0x30:br(P&N);return;case 0x50:br(!(P&V));return;case 0x70:br(P&V);return;
    case 0x90:br(!(P&C));return;case 0xB0:br(P&C);return;case 0xD0:br(!(P&Z));return;case 0xF0:br(P&Z);return;
    case 0x20:{u16 t=F8;t|=rd(PC)<<8;push(PC>>8);push(PC);PC=t;cyc+=6;return;}
    case 0x60:PC=pop();PC|=pop()<<8;PC++;cyc+=6;return; case 0x40:P=pop();PC=pop();PC|=pop()<<8;cyc+=6;return;
    case 0x4C:{u16 t=F8;t|=rd(PC)<<8;PC=t;cyc+=3;return;} case 0x6C:{u16 t=F8;t|=rd(PC)<<8;PC=rd(t)|rd((t&0xff00)|((t+1)&0xff))<<8;cyc+=5;return;}
    case 0x48:push(A);cyc+=3;return;case 0x68:A=pop();nz(A);cyc+=4;return;case 0x08:push(P|0x30);cyc+=3;return;case 0x28:P=pop();cyc+=4;return;
    case 0xAA:X=A;nz(X);cyc+=2;return;case 0x8A:A=X;nz(A);cyc+=2;return;case 0xA8:Y=A;nz(Y);cyc+=2;return;case 0x98:A=Y;nz(A);cyc+=2;return;
    case 0xBA:X=S;nz(X);cyc+=2;return;case 0x9A:S=X;cyc+=2;return;
    case 0xE8:nz(++X);cyc+=2;return;case 0xCA:nz(--X);cyc+=2;return;case 0xC8:nz(++Y);cyc+=2;return;case 0x88:nz(--Y);cyc+=2;return;
    case 0x18:P&=~C;cyc+=2;return;case 0x38:P|=C;cyc+=2;return;case 0x58:P&=~I;cyc+=2;return;case 0x78:P|=I;cyc+=2;return;
    case 0xB8:P&=~V;cyc+=2;return;case 0xD8:P&=~D;cyc+=2;return;case 0xF8:P|=D;cyc+=2;return;case 0xEA:cyc+=2;return; }
  if(cc==2){ // shifts, inc, dec
    static const int m2[8]={0,1,-1,4,-2,2,-2,5}; int m=m2[bb]; int o;
    if(m==-2||(m==0)||(aa==4||aa==5)) goto ill;
    if(m==-1){ v=A; cyc+=2; } else { mode(m); cyc+=mc[m]; v=rd(ea); }
    switch(aa){case 0:o=v>>7;v<<=1;P=(P&~C)|o;break;case 1:o=v>>7;v=v<<1|(P&C);P=(P&~C)|o;break;case 2:o=v&1;v>>=1;P=(P&~C)|o;break;
      case 3:o=v&1;v=v>>1|(P&C)<<7;P=(P&~C)|o;break;case 6:v--;break;case 7:v++;break;}
    nz(v); if(m==-1)A=v; else wrx(ea,v); return; }
ill: fprintf(stderr,"bad opcode %02X at %04X cycle %lld\n",op,PC-1,(long long)cyc); exit(3); }
int main(int n,char**a){
  FILE*f=fopen(a[1],"rb"); if(!f){puts("no input");return 1;} fseek(f,0,2); int sz=ftell(f); fseek(f,0,0); u8*b=malloc(sz); fread(b,1,sz,f); fclose(f);
  double secs=atof(a[3]); int song=n>4?atoi(a[4]):0; songsel=song; pal=n>5?atoi(a[5]):0; lg=fopen(a[2],"wb"); isnsf=!memcmp(b,"NESM",4);
  double fc=pal?33247.5:29780.5; i64 end=(i64)(secs*(pal?1662607.0:1789772.727)); if(pal){d_per=398;d_next=398;}
  i64 maxplay=0,over=0,frames=0; double sum=0; S=0xfd; P=0x24;
  if(isnsf){
    u16 load=b[8]|b[9]<<8,init=b[10]|b[11]<<8,play=b[12]|b[13]<<8; int off=load&4095; romsz=sz-128+off; rom=calloc(romsz+4096,1); memcpy(rom+off,b+128,sz-128);
    int any=0; for(int i=0;i<8;i++){bank[i]=b[0x70+i];any|=bank[i];} if(!any)for(int i=0;i<8;i++)bank[i]=i-((load>>12)-8);
    A=song;X=pal;Y=0; push(0x4f);push(0xff); PC=init; while(PC!=0x5000){step();d_run();if(cyc>end)break;}
    double t=cyc+1000; i64 st;
    while(cyc<end){ if(cyc<t){cyc=(i64)(t+0.999);} else over++; d_run(); st=cyc; rec(cyc,0,0); frames++; push(0x4f);push(0xff); PC=play; while(PC!=0x5000){step();d_run();if(cyc-st>400000){puts("play never returns");return 2;}}
      rec(cyc,1,0); if(cyc-st>maxplay)maxplay=cyc-st; sum+=cyc-st; t+=fc; }
  } else {
    int np=b[4]; romsz=np*16384; npages=np*2; rom=b+16; for(int i=0;i<4;i++)bank[i]=255; PC=rd(0xfffc)|rd(0xfffd)<<8; double t=fc;
    while(cyc<end){ if(cyc>=t){t+=fc;vbl=1;if(nmi_on){rec(cyc,0,0);frames++;nframes++;push(PC>>8);push(PC);push((P|0x20)&~0x10);PC=rd(0xfffa)|rd(0xfffb)<<8;P|=I;cyc+=7;}} step(); d_run(); }
  }
  fclose(lg); printf("%lld frames, %.2f s, play routine avg %.0f max %lld cycles, %lld late frames, DMC DMA %lld cycles, %lld writes to ROM\n",(long long)frames,(double)cyc/(pal?1662607.0:1789772.727),frames?sum/frames:0,(long long)maxplay,(long long)over,(long long)dma,(long long)bad); return 0; }
