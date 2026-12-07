/* ProcessIO の USB コマンド処理部分の差分テスト用ハーネス。
   同じ乱数列でコマンド・送受信バッファのビジー状態・USB 状態を与え、
   送信パケット・EEPROM 書き込み・リセット・受信再開の記録と内部状態をハッシュにして出力する。 */
#include <stdio.h>
#include <stdlib.h>
#include <setjmp.h>
#include "GenericTypeDefs.h"

/* ---- スタブ ---- */
#define CONFIGURED_STATE 32
#define HID_EP4 1
BYTE USBDeviceState, USBSuspendControl, WREG, UCON;
struct { unsigned SUSPND:1; } UCONbits;
BYTE sw_now_fix;
static int rx_busy, tx_busy;
static unsigned long long h = 1469598103934665603ULL;
static void hb(const void*p,int n){ const unsigned char*c=p; while(n--){ h^=*c++; h*=1099511628211ULL; } }
static void hv(unsigned v){ hb(&v,sizeof v); }
static jmp_buf reset_jmp;
static int handle_seq = 1;
#define HIDRxHandleBusy(hd) (rx_busy)
#define HIDTxHandleBusy(hd) (tx_busy)
static USB_HANDLE stub_tx(int ep, BYTE *data, int len){ hv(0x7101); hv(ep); hv(len); hb(data, 64); hv(data == (BYTE*)0); return (USB_HANDLE)(size_t)(handle_seq++); }
static USB_HANDLE stub_rx(int ep, BYTE *data, int len){ hv(0x7202); hv(ep); hv(len); return (USB_HANDLE)(size_t)(handle_seq++); }
#define HIDTxPacket(ep,data,len) stub_tx(ep,data,len)
#define HIDRxPacket(ep,data,len) stub_rx(ep,data,len)
static void WriteEEPROM(BYTE adr, BYTE data){ hv(0x7303); hv(adr); hv(data); }
static void Reset(void){ hv(0x7404); hv(UCON); hv(UCONbits.SUSPND); longjmp(reset_jmp, 1); }

#include GENFILE

extern unsigned char ReceivedDataBuffer[64], ToSendDataBuffer[64];
static unsigned long long rs;
static unsigned rnd(void){ rs = rs*6364136223846793005ULL + 1442695040888963407ULL; return (unsigned)(rs>>33); }

int main(int argc, char **argv){
    long steps = atol(argv[2]), i; int k;
    /* 0x40（公式 Ver005 にあったデバッグ用コマンド）は 0.0.5c で削除した。応答しないので送らない */
    static const BYTE cmds[] = {0x56, 0x30, 0x31, 0x32, 0x55};
    long ncmd[256] = {0};
    rs = strtoull(argv[1], 0, 10);
    for(k = 0; k < OUTPUT_NUM*EEPROM_DATA_SIZE; k++) ((BYTE*)eeprom_data)[k] = rnd();
    for(i = 0; i < steps; i++){
        /* 受信データ: 主に既知コマンド、たまに未知コマンド */
        for(k = 0; k < 64; k++) ReceivedDataBuffer[k] = rnd();
        ReceivedDataBuffer[0] = (rnd()%8 == 0) ? rnd() : cmds[rnd()%5];
        if(ReceivedDataBuffer[0] == 0x40) ReceivedDataBuffer[0] = 0x41;
        if(rnd()%10 < 7){ ReceivedDataBuffer[1]=0x55; ReceivedDataBuffer[2]=0xAA; ReceivedDataBuffer[3]=0xFF; ReceivedDataBuffer[4]=0xAA; ReceivedDataBuffer[5]=0x55; }
        if(rnd()%10 < 2){ ReceivedDataBuffer[1 + rnd()%5] ^= 1 << (rnd()%8); }   /* 合言葉を 1 ビットだけ壊す */
        if(rnd()%2) ReceivedDataBuffer[6] = rnd()%8;                          /* 範囲内・範囲外の境界付近 */
        if(rnd()%2) ReceivedDataBuffer[7] = rnd()%10;
        if(rnd()%30 == 0){ for(k = 0; k < 64; k++) ToSendDataBuffer[k] = rnd(); }
        rx_busy = (rnd()%6 == 0); tx_busy = (rnd()%5 == 0);
        USBDeviceState = (rnd()%10 == 0) ? rnd()%40 : CONFIGURED_STATE;
        USBSuspendControl = (rnd()%15 == 0);
        if(rnd()%20 == 0) eeprom_data_sw = rnd();
        if(rnd()%20 == 0) led_on_checkbox = rnd();
        if(rnd()%20 == 0) sw_now_fix = rnd()%2;
        UCON = rnd(); UCONbits.SUSPND = rnd()%2; buffur_clear_flag = 0;
        ncmd[ReceivedDataBuffer[0]]++;
        if(setjmp(reset_jmp) == 0) ProcessIO_USB();
        hb(ToSendDataBuffer, 64); hb(eeprom_data, OUTPUT_NUM*EEPROM_DATA_SIZE); hb(&eeprom_data_sw, 1);
        hb(&led_on_checkbox, 1); hb(&buffur_clear_flag, 1); hv((unsigned)(size_t)USBInHandle); hv((unsigned)(size_t)USBOutHandle);
        hv(UCON); hv(UCONbits.SUSPND);
    }
    fprintf(stderr, "commands:"); for(k = 0; k < 5; k++) fprintf(stderr, " %02X:%ld", cmds[k], ncmd[cmds[k]]); fprintf(stderr, "\n");
    printf("final %016llx\n", h);
    return 0;
}
