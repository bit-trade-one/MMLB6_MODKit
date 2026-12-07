/* Robustness test of the LED patterns against ANY settings bytes (AGENTS.md 6.8).
   The board can hold settings the config app would never write (old settings files, settings written
   for another pattern or by another firmware). For the target pattern types, every one of the 9 bytes
   (except TYPE) is fully random 0-255; the other channels run official patterns with app-like values.
   Checked:
     - every output LED_Out_Duty[] stays in 0..100 in every 1 ms step
     - no out-of-range array index, no division by zero, no invalid shift
       (built with -fsanitize=bounds,integer-divide-by-zero,shift -fsanitize-trap=all: such a bug stops the
        program, and run_robust.sh reports it as a crash)
     - no endless loop (run_robust.sh stops the program after a time limit)
   Build options (run_robust.sh sets them):
     -DTARGET_MASK=0x...   bit n = pattern type n gets fully random bytes
   ASCII only. */
#include <stdio.h>
#include <stdlib.h>
#include "GenericTypeDefs.h"
#include "app.h"
BYTE TMR2; BYTE port_rc0 = 1;
#include GENFILE
extern BYTE LED_Out_Duty[];

#ifndef TARGET_MASK
#define TARGET_MASK 0
#endif

static unsigned long long rs;
static unsigned rnd(void){ rs = rs*6364136223846793005ULL + 1442695040888963407ULL; return (unsigned)(rs>>33); }
static int verbose;
static void low_isr_1ms(void){            /* same as the TMR1 part of YourLowPriorityISRCode (LED variables only) */
    BYTE fi;
    timer_led_time_counter++;
    init_delay_time_1s_timer++;
    if(init_delay_time_1s_timer >= 1000){ init_delay_time_1s_timer = 0;
        for(fi=0;fi<OUTPUT_NUM;fi++) if(init_delay_time_counter[fi] > 0) init_delay_time_counter[fi]--; }
}
static int is_target(int t){ return t >= 0 && t < 32 && ((TARGET_MASK >> t) & 1); }
static int pick_target(void){ int t; do { t = rnd() % (OUTPUT_TYPE_MAX + 1); } while(!is_target(t)); return t; }
/* official pattern (not a target) with values the config app can write (same ranges as harness.c) */
static void any_bytes_channel(BYTE *d, int type);
static void app_like_channel(BYTE *d){
    int j, t, n = 0;
    for(t=0;t<=OUTPUT_TYPE_MAX;t++) if(!is_target(t) && t != OUTPUT_TYPE_ROTATIONG_LIGHT) n++;
    if(n == 0){ any_bytes_channel(d, pick_target()); return; }   /* every official type is a target */
    do { t = rnd() % (OUTPUT_TYPE_MAX + 1); } while(is_target(t) || t == OUTPUT_TYPE_ROTATIONG_LIGHT);
    d[TYPE_INDEX] = t; d[NUM_INDEX] = (rnd()%3==0) ? 0 : rnd()%6; d[INIT_DELAY_INDEX] = (rnd()%3==0) ? rnd()%3 : 0;
    d[BRIGHTNESS_INDEX] = 1 + rnd()%20;
    for(j=VALUE1_INDEX;j<=VALUE5_INDEX;j++) d[j] = rnd()%256;
    d[VALUE1_INDEX] = 1 + rnd()%10; d[VALUE2_INDEX] = rnd()%8; d[VALUE4_INDEX] = rnd()%8;
}
static void any_bytes_channel(BYTE *d, int type){
    int j;
    for(j=0;j<EEPROM_DATA_SIZE;j++) d[j] = rnd();
    if(rnd()%4==0) for(j=1;j<EEPROM_DATA_SIZE;j++) d[j] = (rnd()%2) ? 0 : 0xFF;   /* extremes */
    if(rnd()%3==0) d[INIT_DELAY_INDEX] = 0;     /* otherwise the channel often waits for minutes */
    if(rnd()%3==0) d[NUM_INDEX] = 0;
    d[TYPE_INDEX] = type;
}

int main(int argc, char **argv){
    long cases = atol(argv[2]), c, bad = 0, steps_total = 0, target_steps = 0, target_lit = 0;
    int ch;
    rs = strtoull(argv[1],0,10);
    verbose = (argc > 3);
    if(TARGET_MASK == 0){ printf("no target pattern types\n"); return 2; }
    for(c=0;c<cases && bad==0;c++){
        int i, steps, mode = rnd()%4;
        for(ch=0;ch<OUTPUT_NUM;ch++){
            if(mode == 0 || rnd()%3 != 0) any_bytes_channel(eeprom_data[ch], pick_target());
            else app_like_channel(eeprom_data[ch]);
        }
        if(mode == 1){ int t = pick_target(); for(ch=0;ch<OUTPUT_NUM;ch++) eeprom_data[ch][TYPE_INDEX] = t; }  /* all channels the same type */
        led_on_checkbox = (rnd()%4==0) ? rnd() : 0xFF;
        eeprom_data_sw = (rnd()%2) ? 0 : rnd()%5;
        buffur_clear_flag = 1;
        if(verbose){ int j; printf("case %ld:", c); for(ch=0;ch<OUTPUT_NUM;ch++){ printf(" ["); for(j=0;j<EEPROM_DATA_SIZE;j++) printf("%s%u", j?",":"", eeprom_data[ch][j]); printf("]"); } printf(" check=%02x sw=%u\n", led_on_checkbox, eeprom_data_sw); fflush(stdout); }
        steps = 3000 + rnd()%20000;
        for(i=0;i<steps;i++){
            int t, ticks = (rnd()%50==0) ? rnd()%200 : rnd()%4;
            for(t=0;t<ticks;t++) low_isr_1ms();
            TMR2 = rnd();
            if(rnd()%300==0) port_rc0 ^= 1;
            ProcessIO();
            steps_total++;
            for(ch=0;ch<OUTPUT_NUM;ch++){
                if(is_target(eeprom_data[ch][TYPE_INDEX])){ target_steps++; if(LED_Out_Duty[ch] > 0) target_lit++; }
                if(LED_Out_Duty[ch] > 100){
                    if(bad < 5) printf("case %ld step %d: channel %d (type %u) output %u > 100\n", c, i, ch, eeprom_data[ch][TYPE_INDEX], LED_Out_Duty[ch]);
                    bad++;
                }
            }
        }
    }
    fprintf(stderr, "%ld steps, target channel-steps %ld (lit %ld)\n", steps_total, target_steps, target_lit);
    if(bad == 0 && (target_steps == 0 || target_lit == 0)){ printf("coverage too low\n"); bad++; }
    printf(bad ? "ROBUST: FAIL (%ld)\n" : "ROBUST: OK\n", bad);
    return bad ? 1 : 0;
}
