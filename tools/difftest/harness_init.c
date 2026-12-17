#include <stdio.h>
#include <stdlib.h>
#include "GenericTypeDefs.h"
#include "app.h"
BYTE eeprom_data[OUTPUT_NUM][EEPROM_DATA_SIZE]; BYTE eeprom_data_sw; BYTE rom_img[256];
static unsigned long long h = 1469598103934665603ULL;
static void hb(const void*p,int n){ const unsigned char*c=p; while(n--){ h^=*c++; h*=1099511628211ULL; } }
unsigned char ReadEEPROM(int adr){ hb(&adr, sizeof adr); return rom_img[adr & 0xFF]; }
#include GENFILE
static unsigned long long rs; static unsigned rnd(void){ rs = rs*6364136223846793005ULL + 1442695040888963407ULL; return (unsigned)(rs>>33); }
int main(int argc,char**argv){ long n = atol(argv[2]), i; int k; rs = strtoull(argv[1],0,10);
  for(i=0;i<n;i++){ for(k=0;k<256;k++){ rom_img[k] = (rnd()%3) ? rnd()%10 : rnd(); }
    for(k=0;k<OUTPUT_NUM*EEPROM_DATA_SIZE;k++) ((BYTE*)eeprom_data)[k] = rnd();
    eeprom_data_sw = rnd(); init_eeprom_part(); hb(eeprom_data, sizeof eeprom_data); hb(&eeprom_data_sw, 1); }
  printf("final %016llx\n", h); return 0; }
