#include <p18f14k50.h>
#include "app.h"
#include "l_lib.h"

BYTE sw_now_fix=0;
BYTE sw_now_fix_pre=0;
BYTE sw_press_on_cnt=0;
BYTE sw_press_off_cnt=0;



void Switch_Input(void)
{
    BYTE sw_now;

    sw_now 	= INPUT1;

	if(sw_now == R_ON)
    {
    	sw_press_on_cnt++;
        if( sw_press_on_cnt >= SW_ON_DEBOUNCE_TIME)
        {
        	sw_now_fix = N_ON;
            sw_press_on_cnt = SW_ON_DEBOUNCE_TIME;
        }
		sw_press_off_cnt = 0;
    }
    else
    {
        sw_press_off_cnt++;
        if(sw_press_off_cnt >= SW_OFF_DEBOUNCE_TIME)
        {
            sw_now_fix = N_OFF;
        	sw_press_off_cnt = SW_OFF_DEBOUNCE_TIME;
        }
		sw_press_on_cnt = 0;
    }

      // handling of switch edges
	// Toggle on OFF->ON (INPUT_TYPE_TOGGLE_ON) / on ON->OFF (INPUT_TYPE_TOGGLE_OFF).
	// Both do the same thing, so they are merged (the two edge conditions never hold at the same time)
	if( (sw_now_fix_pre == N_OFF && sw_now_fix == N_ON && eeprom_data_sw == INPUT_TYPE_TOGGLE_ON)
		|| (sw_now_fix_pre == N_ON && sw_now_fix == N_OFF && eeprom_data_sw == INPUT_TYPE_TOGGLE_OFF) )
	{
		if(sw_led_on_status == 0)
		{
			buffur_clear_flag = 1;
			sw_led_on_status = 1;
		}
		else
		{
			sw_led_on_status = 0;
		}
	}

	// remember the current value
    sw_now_fix_pre = sw_now_fix;
}




