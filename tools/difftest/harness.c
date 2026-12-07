/* ProcessIO 差分テスト用ハーネス。
   同じ乱数列で入力（スイッチ、タイマ、設定変更、TMR2）を与え、
   各ステップ後の状態をハッシュにして出力する。 */
#include <stdio.h>
#include <stdlib.h>
#include "GenericTypeDefs.h"
#include "app.h"
BYTE TMR2; BYTE port_rc0 = 1;
#include GENFILE
extern BYTE LED_Out_Duty[], LED_Out_Duty_min_random[], led_on_loop_counter[], led_para_update_flag[], led_on_flash_counter[], init_delay_time_counter[];
extern WORD led_time_counter[], led_time_interval_counter[], led_duty_speed[], led_flash_time_counter[];
static unsigned long long rs;
static unsigned rnd(void){ rs = rs*6364136223846793005ULL + 1442695040888963407ULL; return (unsigned)(rs>>33); }
static unsigned long long h = 1469598103934665603ULL;
static long cov[8][2];
static void hb(const void*p,int n){ const unsigned char*c=p; while(n--){ h^=*c++; h*=1099511628211ULL; } }
static void low_isr_1ms(void){            /* YourLowPriorityISRCode の TMR1 部分と同じ処理（LED 処理に関係する変数だけ） */
    BYTE fi;
    timer_led_time_counter++;
    init_delay_time_1s_timer++;
    if(init_delay_time_1s_timer >= 1000){ init_delay_time_1s_timer = 0;
        for(fi=0;fi<OUTPUT_NUM;fi++) if(init_delay_time_counter[fi] > 0) init_delay_time_counter[fi]--; }
}
/* EXCLUDE_MASK: bit n = do not use pattern type n (an existing pattern changed on purpose: changed_patterns.txt).
   Such a channel is set to OUTPUT_TYPE_NONE. The random sequence stays exactly the same as without the mask,
   so the other patterns are exercised the same way (the existing mutation lists were tuned with it). */
#ifndef EXCLUDE_MASK
#define EXCLUDE_MASK 0
#endif
static void rand_channel(int ch){
    int j; BYTE *d = eeprom_data[ch];
    d[TYPE_INDEX] = rnd()%8; d[NUM_INDEX] = (rnd()%3==0) ? 0 : rnd()%6; d[INIT_DELAY_INDEX] = (rnd()%3==0) ? rnd()%3 : 0;
    d[BRIGHTNESS_INDEX] = rnd()%26;
    for(j=VALUE1_INDEX;j<=VALUE5_INDEX;j++) d[j] = rnd()%256;
    if(rnd()%2){ d[VALUE1_INDEX] = rnd()%12; }          /* 速さ・回数系は小さい値も多めに */
    if(rnd()%2){ d[VALUE2_INDEX] = rnd()%8; d[VALUE4_INDEX] = rnd()%8; }  /* 時間系の上位バイトを小さく */
    /* ゆらぎは強さ 0 だと TMR2 % 0 になる（PC ではゼロ除算で異常終了）。設定アプリの最小値は 1 なので 1 以上にする */
    if(d[TYPE_INDEX] == OUTPUT_TYPE_CANDLE && d[BRIGHTNESS_INDEX] == 0) d[BRIGHTNESS_INDEX] = 1 + rnd()%5;
    /* muzzle flash: the high bytes of its two intervals are VALUE3 / VALUE5 (not VALUE2 / VALUE4), so make them small
       too, otherwise a burst usually lasts minutes and its cycle end (LED_cycle_end) is rarely reached */
    if(d[TYPE_INDEX] == OUTPUT_TYPE_MUZZLE_FLASH && rnd()%2){ d[VALUE3_INDEX] = rnd()%4; d[VALUE5_INDEX] = rnd()%4; }
    /* slow blink / rotating beacon: fade times under 100 ms take another path in LED_duty_cal (dc_w2 == 0);
       the config app allows down to 20 ms */
    if((d[TYPE_INDEX] == OUTPUT_TYPE_SLOW_BLINK || d[TYPE_INDEX] == OUTPUT_TYPE_ROTATIONG_LIGHT) && rnd()%4 == 0){ d[VALUE2_INDEX] = 0; d[VALUE1_INDEX] = rnd()%100; }
    if((EXCLUDE_MASK >> d[TYPE_INDEX]) & 1) d[TYPE_INDEX] = OUTPUT_TYPE_NONE;
}
int main(int argc,char**argv){
    long steps = atol(argv[2]); long i; int ch;
    rs = strtoull(argv[1],0,10);
    for(ch=0;ch<OUTPUT_NUM;ch++) rand_channel(ch);
    eeprom_data_sw = (rnd()%2) ? 0 : rnd()%5; buffur_clear_flag = 1;
    for(i=0;i<steps;i++){
        int t, ticks = (rnd()%50==0) ? rnd()%200 : rnd()%4;
        for(t=0;t<ticks;t++) low_isr_1ms();
        TMR2 = rnd();
        if(rnd()%300==0) port_rc0 ^= 1;
        if(rnd()%3000==0){ ch = rnd()%OUTPUT_NUM; rand_channel(ch); led_on_checkbox = (rnd()%4==0) ? rnd() : 0xFF; buffur_clear_flag = 1; }
        if(rnd()%6000==0){  /* 設定アプリと同様に、回転灯は 3 チャンネル分（1-3 または 4-6）をまとめて設定 */
            int g = (rnd()%2) ? 0 : 3, k, j;
            rand_channel(g); eeprom_data[g][TYPE_INDEX] = OUTPUT_TYPE_ROTATIONG_LIGHT;
            if((EXCLUDE_MASK >> OUTPUT_TYPE_ROTATIONG_LIGHT) & 1) eeprom_data[g][TYPE_INDEX] = OUTPUT_TYPE_NONE;
            for(k=1;k<3;k++) for(j=0;j<EEPROM_DATA_SIZE;j++) eeprom_data[g+k][j] = eeprom_data[g][j];
            buffur_clear_flag = 1;
        }
        if(rnd()%40000==0){ eeprom_data_sw = (rnd()%2) ? 0 : rnd()%5; }
        ProcessIO();
        for(ch=0;ch<OUTPUT_NUM;ch++) cov[eeprom_data[ch][TYPE_INDEX]&7][LED_Out_Duty[ch]>0]++;
        hb(LED_Out_Duty,6); hb(LED_Out_Duty_min_random,6); hb(led_on_loop_counter,6); hb(led_para_update_flag,6);
        hb(led_on_flash_counter,6); hb(init_delay_time_counter,6); hb(led_time_counter,12); hb(led_time_interval_counter,12);
        hb(led_duty_speed,12); hb(led_flash_time_counter,12); hb(&sw_led_on_status,1); hb(&buffur_clear_flag,1);
        hb(&timer_led_time_counter,1); hb(&timer_led_time_counter_pre,1); hb(&duty_max,1); hb(&duty_diff,1);
        hb(&b_para1,1); hb(&b_para2,1); hb(&w_para1,2); hb(&w_para2,2); hb(&w_tmp1,2); hb(&w_tmp3,2);
        if((i+1)%100000==0) printf("%ld %016llx\n", i+1, h);
    }
    { int k; fprintf(stderr, "coverage(type: off/lit):");
      for(k=0;k<8;k++) fprintf(stderr, " %d:%ld/%ld", k, cov[k][0], cov[k][1]);
      fprintf(stderr, "\n"); }
    printf("final %016llx\n", h);
    return 0;
}
