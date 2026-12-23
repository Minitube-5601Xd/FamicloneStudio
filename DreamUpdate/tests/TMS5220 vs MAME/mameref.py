# Takes the functions of MAME's tms5220.cpp as they are, and wraps them in a small program that says phrases.
import sys,re
D=sys.argv[1]; s=open(D+'/tms5220.cpp',encoding='utf-8').read(); h=open(D+'/tms5110r.hxx',encoding='utf-8').read()
def fn(sig):
    i=s.index(sig); j=s.index('\n}\n',i)+3; return s[i:j].replace('tms5220_device::','')
parts=[fn(x) for x in ('int tms5220_device::read_bits(','void tms5220_device::process(','int16_t tms5220_device::clip_analog(','int32_t tms5220_device::matrix_multiply(','int32_t tms5220_device::lattice_filter(','void tms5220_device::parse_frame(')]
rt=re.search(r'static const (?:int|uint8_t|int8_t|unsigned char) reload_table\[4\][^;]*;',s); print(rt.group(0) if rt else 'no reload table')
o='''#include <cstdint>
#include <cstdio>
#include <cstring>
#include <vector>
#include <string>
#define LOGMASKED(...) do{}while(0)
#define FIFO_SIZE 16
'''+h.split('#pragma once')[-1]+'\n'+(rt.group(0) if rt else 'static const int reload_table[4]={0,2,4,6};')+'''
#define INTERP_SHIFT >> m_coeff->interp_coeff[m_IP]
#define TMS5220_HAS_RATE_CONTROL false
static void printbits(long,int){}
struct Cb{bool isunset(){return false;}};
struct Chip{
 const tms5100_coeffs*m_coeff=&tms5220_coeff; std::vector<uint8_t> data; size_t bitpos=0; Cb m_m0_cb;
 int vsm_read(){int b=(bitpos>>3)<data.size()?(data[bitpos>>3]>>(bitpos&7))&1:1; bitpos++; return b;}
 uint8_t m_fifo[16]={}; int m_fifo_head=0,m_fifo_count=0,m_fifo_bits_taken=0; void update_fifo_status_and_ints(){}
 bool m_DDIS=false,m_buffer_empty=false,m_SPEN=true,m_TALK=true,m_TALKD=true,m_OLDE=true,m_OLDP=true,m_inhibit=true,m_zpar=true,m_uv_zpar=true,m_pitch_zero=false;
 uint8_t m_new_frame_energy_idx=0,m_new_frame_pitch_idx=0,m_new_frame_k_idx[10]={0,0,0,0,15,15,15,7,7,7}; int16_t m_current_energy=0,m_current_pitch=0,m_current_k[10]={}; uint16_t m_previous_energy=0;
 uint8_t m_subcycle=1,m_subc_reload=1,m_PC=0,m_IP=0; uint16_t m_pitch_count=0; int32_t m_u[11]={},m_x[10]={}; uint16_t m_RNG=0x1fff; int16_t m_excitation_data=0; uint8_t m_digital_select=0,m_c_variant_rate=0;
 bool new_frame_stop_flag()const{return m_new_frame_energy_idx==0x0F;} bool new_frame_silence_flag()const{return m_new_frame_energy_idx==0;} bool new_frame_unvoiced_flag()const{return m_new_frame_pitch_idx==0;} bool old_frame_silence_flag()const{return m_OLDE;} bool old_frame_unvoiced_flag()const{return m_OLDP;}
'''+'\n'.join(parts)+'''
};
int main(int c,char**v){ int bad=0,tot=0; long long n=0;
 for(int f=1;f<c;f++){ Chip p; FILE*i=fopen((std::string(v[f])+".bin").c_str(),"rb"); int b; while((b=fgetc(i))!=EOF)p.data.push_back(b); fclose(i); p.m_SPEN=true;
  std::vector<int8_t> ref; i=fopen((std::string(v[f])+".raw").c_str(),"rb"); while((b=fgetc(i))!=EOF)ref.push_back((int8_t)b); fclose(i);
  size_t k=0; long diff=-1; while(p.m_TALKD){ int16_t o; p.process(&o,1); int8_t s=o>>8; if(diff<0&&(k>=ref.size()||ref[k]!=s))diff=(long)k; k++; if(k>8000000)break; }
  tot++; n+=k; if(diff>=0||k!=ref.size()){bad++; if(bad<6)printf("%s : different at %ld, MAME %zu samples, FamiStudio %zu\\n",v[f],diff,k,ref.size());} }
 printf("%d phrases, %lld samples, %d with any difference\\n",tot,n,bad); }
'''
open(sys.argv[2],'w',encoding='utf-8').write(o)
