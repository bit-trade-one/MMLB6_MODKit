/* Template: test of one added light pattern (PC build of the firmware LED code, 1 ms per step).
   HOW TO USE (see AGENTS.md 4.5):
     1. Copy this file to tools/difftest/harness_pattern_<name>.c
        and templates/run_pattern_TEMPLATE.sh to tools/difftest/run_pattern_<name>.sh (no edit needed in the .sh)
     2. Set PATTERN_TYPE below to the new OUTPUT_TYPE_<NAME>.
        If the new pattern is related to an existing one (same timing, same shape, ...), set REF_TYPE to that
        existing pattern: channel 1 then runs it with the same 9 bytes, and its output is passed to
        expected_duty() as out_ref (a strong check: "equal to X when ...", "X scaled by ...").
     3. Fill in random_settings() and expected_duty() (the two TODOs) from the agreed specification.
     4. Write tools/difftest/mutations_pattern_<name>.txt (5-10 bugs in the new code; every one must FAIL).
   What this file already checks for every step (do not remove):
     - channel 0 unchecked (led_on_checkbox bit 0 = 0) -> output 0
     - initial delay running, or the number of times (NUM) done -> output 0
   The step in which LED_cycle_end() runs is skipped (the output is not updated in that 1 ms); it is recognized by
   the loop counter going up or the time going back.
   ASCII only. */
#include <stdio.h>
#include <stdlib.h>
#include "GenericTypeDefs.h"
#include "app.h"
BYTE TMR2; BYTE port_rc0 = 1;
#include GENFILE
extern BYTE LED_Out_Duty[], led_on_loop_counter[], init_delay_time_counter[];
extern WORD led_time_counter[];

#define PATTERN_TYPE OUTPUT_TYPE_TODO      /* TODO: the new OUTPUT_TYPE_<NAME> */
/* #define REF_TYPE OUTPUT_TYPE_SLOW_BLINK */ /* optional: existing pattern run on channel 1 with the same bytes */

static unsigned long long rs;
static unsigned rnd(void){ rs = rs*6364136223846793005ULL + 1442695040888963407ULL; return (unsigned)(rs>>33); }
/* duty (0-100) of a brightness step, same table as LED_DUTY_TABLE (steps above 20 -> 100) */
static int duty_of(int step){ static const int t[21] = {0,1,2,3,4,5,6,8,10,12,15,18,22,26,31,36,42,50,65,80,100}; return step < 21 ? t[step] : 100; }
static WORD word_of(const BYTE *d, int lo){ return (WORD)(d[lo] | (d[lo+1] << 8)); }
static long cov_a, cov_b;   /* free counters for coverage of the pattern's own phases (count in expected_duty) */

/* TODO: random settings for the pattern bytes (BRIGHTNESS and VALUE1-5).
   Cover the whole range of every item, including 0, the maximum, out-of-range values the firmware may get
   from an old settings file, and the boundaries between items (for example time 0, very short times). */
static void random_settings(BYTE *d){
    d[BRIGHTNESS_INDEX] = rnd()%23;                       /* 0..22 (21, 22: outside the table -> 100) */
    d[VALUE1_INDEX] = rnd(); d[VALUE2_INDEX] = rnd()%12;  /* example: a time in ms (VALUE2:VALUE1), 0..3071 */
    d[VALUE3_INDEX] = rnd(); d[VALUE4_INDEX] = rnd()%8;
    d[VALUE5_INDEX] = rnd()%23;
}

/* TODO: expected output of channel 0 while it is lit.
   d = the 9 bytes, tm = time in the current cycle (ms, led_time_counter[0]),
   out_ref = output of channel 1 (REF_TYPE) in the same step, or -1 without REF_TYPE.
   Return the expected duty 0-100, or -1 to skip this step (only when the spec really leaves it open).
   Example (a fixed-on pattern at BRIGHTNESS): return duty_of(d[BRIGHTNESS_INDEX]); */
static int expected_duty(const BYTE *d, WORD tm, int out_ref){
    (void)d; (void)tm; (void)out_ref; (void)word_of;
    return -2;   /* not written yet -> the test fails */
}

static void low_isr_1ms(void){            /* same as the TMR1 part of YourLowPriorityISRCode (LED variables only) */
    BYTE fi;
    timer_led_time_counter++;
    init_delay_time_1s_timer++;
    if(init_delay_time_1s_timer >= 1000){ init_delay_time_1s_timer = 0;
        for(fi=0;fi<OUTPUT_NUM;fi++) if(init_delay_time_counter[fi] > 0) init_delay_time_counter[fi]--; }
}

int main(int argc, char **argv){
    long cases = atol(argv[2]), c, bad = 0, lit_steps = 0, unlit = 0, unchecked = 0;
    rs = strtoull(argv[1],0,10);
    (void)argc;
    for(c=0;c<cases;c++){
        int j, ch, steps, i, prev_loop; WORD prev_time;
        BYTE d[EEPROM_DATA_SIZE];
        for(j=0;j<EEPROM_DATA_SIZE;j++) d[j] = 0;
        d[TYPE_INDEX] = PATTERN_TYPE;
        d[NUM_INDEX] = (rnd()%3==0) ? 0 : rnd()%4;        /* 0 = repeat, n = n times */
        d[INIT_DELAY_INDEX] = (rnd()%4==0) ? 1 : 0;       /* initial delay 1 s sometimes */
        random_settings(d);
        for(ch=0;ch<OUTPUT_NUM;ch++) for(j=0;j<EEPROM_DATA_SIZE;j++) eeprom_data[ch][j] = 0;
        for(j=0;j<EEPROM_DATA_SIZE;j++) eeprom_data[0][j] = d[j];
#ifdef REF_TYPE
        for(j=0;j<EEPROM_DATA_SIZE;j++) eeprom_data[1][j] = d[j];
        eeprom_data[1][TYPE_INDEX] = REF_TYPE;
#endif
        led_on_checkbox = (rnd()%10==0) ? 0xFE : 0xFF;    /* sometimes channel 0 unchecked */
        eeprom_data_sw = 0;
        buffur_clear_flag = 1;
        steps = 2000 + rnd()%12000;
        prev_loop = 0; prev_time = 0;
        for(i=0;i<steps;i++){
            int t, ticks = (rnd()%20==0) ? 0 : 1, out0, out_ref = -1, lit, expect;
            for(t=0;t<ticks;t++) low_isr_1ms();
            TMR2 = rnd();
            ProcessIO();
            out0 = LED_Out_Duty[0];
#ifdef REF_TYPE
            out_ref = LED_Out_Duty[1];
#endif
            if(!(led_on_checkbox & 1)){
                unchecked++;
                if(out0 != 0){ if(bad < 10) printf("case %ld step %d: unchecked but out=%d\n", c, i, out0); bad++; }
                continue;
            }
            /* LED_cycle_end ran in this step: the loop counter went up, or (repeating forever, NUM = 0: the counter may
               not move) the time went back. The output is not updated in that step, so skip it */
            if(led_on_loop_counter[0] != prev_loop || led_time_counter[0] < prev_time){
                prev_loop = led_on_loop_counter[0]; prev_time = led_time_counter[0];
                continue;
            }
            prev_time = led_time_counter[0];
#ifdef REF_TYPE
            if(led_time_counter[0] != led_time_counter[1] || led_on_loop_counter[0] != led_on_loop_counter[1]){
                if(bad < 10) printf("case %ld step %d: counters differ from REF_TYPE\n", c, i); bad++; continue; }
#endif
            lit = (init_delay_time_counter[0] == 0) && (d[NUM_INDEX] == 0 || led_on_loop_counter[0] < d[NUM_INDEX]);
            if(!lit){
                unlit++;
                if(out0 != 0){ if(bad < 10) printf("case %ld step %d: not lit but out=%d\n", c, i, out0); bad++; }
                continue;
            }
            expect = expected_duty(d, led_time_counter[0], out_ref);
            if(expect == -2){ printf("expected_duty() is not written yet\n"); bad++; break; }
            if(expect < 0) continue;
            lit_steps++;
            if(out0 != expect){
                if(bad < 10) printf("case %ld step %d: out=%d expected=%d (time %u ms, ref %d)\n", c, i, out0, expect, led_time_counter[0], out_ref);
                bad++;
            }
        }
        if(bad && lit_steps == 0) break;
    }
    fprintf(stderr, "checked %ld lit steps (cov_a %ld, cov_b %ld); not lit %ld; unchecked %ld\n", lit_steps, cov_a, cov_b, unlit, unchecked);
    if(lit_steps == 0 || unlit == 0 || unchecked == 0){ printf("coverage too low\n"); bad++; }
    /* TODO (optional): require the pattern's own phases, e.g. if(cov_a == 0 || cov_b == 0){ printf("coverage too low\n"); bad++; } */
    printf(bad ? "PATTERN: FAIL (%ld)\n" : "PATTERN: OK\n", bad);
    return bad ? 1 : 0;
}
