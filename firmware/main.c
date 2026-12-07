//	LED controller board for models (MMLB6)
//	ver 0.0.5c	2026.12.02	Custom build based on 0.0.5: ROM reduction, source cleanup, debug command 0x40 removed
//	ver 0.0.5	2025.11.10	Fixed the initial-delay bug (corrected when the timer counter is initialized)
//	ver 0.0.4	2025.10.06	Fixed the EEPROM address of the switch setting (0x40 -> 0x50)
//	ver 0.0.3	2025.09.16	Mass production
//	ver 0.0.2	2025.02.xx	Prototype
//	ver 0.0.1	2025.01.17	Prototype


/********************************************************************
 FileName:		main.c
 Dependencies:	See INCLUDES section
 Processor:		PIC18, PIC24, and PIC32 USB Microcontrollers
 Hardware:		This demo is natively intended to be used on Microchip USB demo
 				boards supported by the MCHPFSUSB stack.  See release notes for
 				support matrix.  This demo can be modified for use on other hardware
 				platforms.
 Complier:  	Microchip C18 (for PIC18), C30 (for PIC24), C32 (for PIC32)
 Company:		Microchip Technology, Inc.

 Software License Agreement:

 The software supplied herewith by Microchip Technology Incorporated
 (the "Company") for its PIC(R) Microcontroller is intended and
 supplied to you, the Company's customer, for use solely and
 exclusively on Microchip PIC Microcontroller products. The
 software is owned by the Company and/or its supplier, and is
 protected under applicable copyright laws. All rights are reserved.
 Any use in violation of the foregoing restrictions may subject the
 user to criminal sanctions under applicable laws, as well as to
 civil liability for the breach of the terms and conditions of this
 license.

 THIS SOFTWARE IS PROVIDED IN AN "AS IS" CONDITION. NO WARRANTIES,
 WHETHER EXPRESS, IMPLIED OR STATUTORY, INCLUDING, BUT NOT LIMITED
 TO, IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A
 PARTICULAR PURPOSE APPLY TO THIS SOFTWARE. THE COMPANY SHALL NOT,
 IN ANY CIRCUMSTANCES, BE LIABLE FOR SPECIAL, INCIDENTAL OR
 CONSEQUENTIAL DAMAGES, FOR ANY REASON WHATSOEVER.

********************************************************************
********************************************************************/

#ifndef MAIN_C
#define MAIN_C

/** INCLUDES *******************************************************/
#include <p18f14k50.h>
#include <timers.h>
#include "./USB/usb.h"
#include "HardwareProfile.h"
#include "./USB/usb_function_hid.h"
#include "app.h"
#include "eeprom.h"
#include "l_lib.h"

/** CONFIGURATION **************************************************/
#pragma config CPUDIV = NOCLKDIV
#pragma config USBDIV = OFF
#pragma config FOSC   = HS
#pragma config PLLEN  = ON
#pragma config FCMEN  = OFF
#pragma config IESO   = OFF
#pragma config PWRTEN = OFF
#pragma config BOREN  = OFF
#pragma config BORV   = 30
#pragma config WDTEN  = OFF
#pragma config WDTPS  = 32768
#pragma config MCLRE  = OFF
#pragma config HFOFST = OFF
#pragma config STVREN = ON
#pragma config LVP    = OFF
#pragma config XINST  = OFF
#pragma config BBSIZ  = OFF
#pragma config CP0    = OFF
#pragma config CP1    = OFF
#pragma config CPB    = OFF
#pragma config WRT0   = OFF
#pragma config WRT1   = OFF
#pragma config WRTB   = OFF
#pragma config WRTC   = OFF
#pragma config EBTR0  = OFF
#pragma config EBTR1  = OFF
#pragma config EBTRB  = OFF


/** PRIVATE PROTOTYPES *********************************************/
static void InitializeSystem(void);
void ProcessIO(void);
void UserInit(void);
BYTE LED_duty_cal(void);
BYTE LED_duty_from_index(void);
void LED_cycle_end(void);
void LED_load_on_off_time(void);
void CMD_send_reply(void);
BYTE CMD_magic_ok(void);
void YourHighPriorityISRCode();
void YourLowPriorityISRCode();



/* Timer0 1.0ms */
/* 1000us / ( 0.021us x 4 ) = 12000  48MHz = 1/48us = 0.021us */
/* 12000 / 1 = 12000    prescaler = 1 */
/* 0x10000 - 0x2EE0 = 0xD120    16-bit counter */
//#define WRITE_TIMER0_COUNT        0xD120        //Timer0 period
/* Timer0 0.1ms */
/* 100us / ( 0.021us x 4 ) = 1200  48MHz = 1/48us = 0.021us */
/* 1200 / 1 = 1200    prescaler = 1 */
/* 0x10000 - 0x04B0 = 0xFB50    16-bit counter */
#define WRITE_TIMER0_COUNT      0xFB50        //Timer0 period
#define WRITE_TIMER0_COUNT_L    0x50        //Timer0 period
#define WRITE_TIMER0_COUNT_H	0xFB        //Timer0 period
/* Timer1 1.0ms */
/* 1000us / ( 0.021us x 4 ) = 12000  48MHz = 1/48us = 0.021us */
/* 12000 / 1 = 12000    prescaler = 1 */
/* 0x10000 - 0x2EE0 = 0xD120    16-bit counter */
#define WRITE_TIMER1_COUNT      0xD120        //Timer1 period
#define WRITE_TIMER1_COUNT_L    0x20        //Timer1 period
#define WRITE_TIMER1_COUNT_H	0xD1        //Timer1 period




/** VARIABLES ******************************************************/
// Variables without an initializer are 0 at startup.
// (The startup code c018iz clears RAM 0x000-0x2FF on every start: "FILES c018iz.o" in rm18f14k50.lkr.
//  If you switch back to c018i.o they are NOT cleared, so add "= 0" initializers.)
#pragma udata
#define VERSION_STR_LEN		6
char	c_version[]="0.0.5c";	// custom build based on the official Ver005 (suffix "c"). Update VERSION_STR_LEN if the length changes
USB_HANDLE USBOutHandle;
USB_HANDLE USBInHandle;

BYTE sw_led_on_status;
BYTE led_on_loop_counter[OUTPUT_NUM];	// LED ON repeat counter
WORD led_time_counter[OUTPUT_NUM];	// LED ON/OFF time counter
BYTE timer_led_time_counter;
BYTE timer_led_time_counter_pre;
WORD led_time_interval_counter[OUTPUT_NUM];
BYTE led_para_update_flag[OUTPUT_NUM];
WORD led_duty_speed[OUTPUT_NUM];
BYTE led_on_flash_counter[OUTPUT_NUM];	// LED ON flash counter
WORD led_flash_time_counter[OUTPUT_NUM];	// LED flash time counter

#define LED_MAX_DUTY 100
BYTE LED_Out_Duty[OUTPUT_NUM];
BYTE LED_Out_Duty_fix[OUTPUT_NUM];
BYTE LED_Out_Duty_min_random[OUTPUT_NUM];
BYTE output_duty_count;
#define CANDLE_OUTPUT_INTERVAL 			1500	// candle: base cycle time
#define CANDLE_OUTPUT_INTERVAL_SPEED	150		// candle: base time for the speed
#define CANDLE_OUTPUT_DUTY_SPEED		200		// candle: base time for the duty change
#define FLUORESCENT_LAMP_OUTPUT_INTERVAL 		3500	// fluorescent lamp: base cycle time
#define FLUORESCENT_LAMP_OUTPUT_INTERVAL_SPEED	500		// fluorescent lamp: base time for the frequency
#define FLUORESCENT_LAMP_OUTPUT_DUTY_SPEED		200		// fluorescent lamp: base time for the duty change
#define MUZZLE_FLASH_OUTPUT_DUTY_SPEED		200			// muzzle flash: base time for the duty change

BYTE eeprom_data_sw;
BYTE eeprom_data[OUTPUT_NUM][EEPROM_DATA_SIZE];

#define LED_DUTY_TABLE_NUM 21
rom BYTE LED_DUTY_TABLE[LED_DUTY_TABLE_NUM] = {0, 1, 2, 3, 4, 5, 6, 8, 10, 12, 15, 18, 22, 26, 31, 36, 42, 50, 65, 80, 100};

BYTE buffur_clear_flag;
WORD init_delay_time_1s_timer;
BYTE init_delay_time_counter[OUTPUT_NUM];

BYTE led_on_checkbox = 0xFF;



// ---- Work variables used only by the main loop (ProcessIO and the LED_ functions) ----
// They are in access RAM (0x00-0x5F): no bank switching is needed, which saves a lot of ROM.
// - Do not use them in interrupt handlers (writing them there would corrupt the main-loop calculation).
// - Access RAM is also used by MATH_DATA (20 B) and .tmpdata (6 B). As of 2026-12: 74 of 96 B used, 22 B free.
// - Declare them with 'near' inside this #pragma udata access section.
#pragma udata access work_access
near BYTE pio_fi;	// loop counter of ProcessIO (channel number 0-5 in the LED part)
near BYTE pio_fj;
near BYTE eeprom_data_cp[EEPROM_DATA_SIZE];	// settings of the channel being processed (copy of eeprom_data[pio_fi])
// temporary variables for the pattern calculations
near WORD w_tmp1;
near WORD w_tmp3;
near WORD w_para1;
near WORD w_para2;
near BYTE b_para1;
near BYTE b_para2;
near BYTE duty_max;	// always assigned before use (no initial value needed)
near BYTE duty_diff;
// State of the channel being processed: loaded from the arrays [pio_fi] at the top of the ProcessIO loop, written back at the end
near WORD ch_time;	// led_time_counter (elapsed time in the cycle, ms)
near BYTE ch_loop;	// led_on_loop_counter (number of times lit, max 0xFF)
near BYTE ch_upd;	// led_para_update_flag (0: choose the parameters of the next cycle)
near BYTE ch_flash;	// led_on_flash_counter (fluorescent/muzzle: remaining flashes; rotating beacon: active output 0-2)
near WORD ch_interval;	// led_time_interval_counter (cycle length, ms)
near WORD ch_dspeed;	// led_duty_speed (candle: duty change time; muzzle: interval between bursts, ms)
near WORD ch_ftime;	// led_flash_time_counter (length of one flash, ms)
near BYTE ch_minrand;	// LED_Out_Duty_min_random (candle: minimum duty)
// work variables of LED_duty_cal
near WORD dc_w1;
near WORD dc_w2;
near WORD dc_w3;
near BYTE dc_out;
near BYTE dc_first_half;
#pragma udata

// buffers used for USB transfers are declared here
#pragma udata usbram2

unsigned char ReceivedDataBuffer[64];
unsigned char ToSendDataBuffer[64];

#pragma udata

/** VECTOR REMAPPING ***********************************************/
#if defined(__18CXX)
	//On PIC18 devices, addresses 0x00, 0x08, and 0x18 are used for
	//the reset, high priority interrupt, and low priority interrupt
	//vectors.  However, the current Microchip USB bootloader 
	//examples are intended to occupy addresses 0x00-0x7FF or
	//0x00-0xFFF depending on which bootloader is used.  Therefore,
	//the bootloader code remaps these vectors to new locations
	//as indicated below.  This remapping is only necessary if you
	//wish to program the hex file generated from this project with
	//the USB bootloader.  If no bootloader is used, edit the
	//usb_config.h file and comment out the following defines:
	//#define PROGRAMMABLE_WITH_USB_HID_BOOTLOADER
	//#define PROGRAMMABLE_WITH_USB_LEGACY_CUSTOM_CLASS_BOOTLOADER
	
	#if defined(PROGRAMMABLE_WITH_USB_HID_BOOTLOADER)
		#define REMAPPED_RESET_VECTOR_ADDRESS			0x1000
		#define REMAPPED_HIGH_INTERRUPT_VECTOR_ADDRESS	0x1008
		#define REMAPPED_LOW_INTERRUPT_VECTOR_ADDRESS	0x1018
	#elif defined(PROGRAMMABLE_WITH_USB_MCHPUSB_BOOTLOADER)	
		#define REMAPPED_RESET_VECTOR_ADDRESS			0x800
		#define REMAPPED_HIGH_INTERRUPT_VECTOR_ADDRESS	0x808
		#define REMAPPED_LOW_INTERRUPT_VECTOR_ADDRESS	0x818
	#else	
		#define REMAPPED_RESET_VECTOR_ADDRESS			0x00
		#define REMAPPED_HIGH_INTERRUPT_VECTOR_ADDRESS	0x08
		#define REMAPPED_LOW_INTERRUPT_VECTOR_ADDRESS	0x18
	#endif
	
	#if defined(PROGRAMMABLE_WITH_USB_HID_BOOTLOADER)||defined(PROGRAMMABLE_WITH_USB_MCHPUSB_BOOTLOADER)
	extern void _startup (void);        // See c018i.c in your C18 compiler dir
	#pragma code REMAPPED_RESET_VECTOR = REMAPPED_RESET_VECTOR_ADDRESS
	void _reset (void)
	{
	    _asm goto _startup _endasm
	}
	#endif
	#pragma code REMAPPED_HIGH_INTERRUPT_VECTOR = REMAPPED_HIGH_INTERRUPT_VECTOR_ADDRESS
	void Remapped_High_ISR (void)
	{
	     _asm goto YourHighPriorityISRCode _endasm
	}
	#pragma code REMAPPED_LOW_INTERRUPT_VECTOR = REMAPPED_LOW_INTERRUPT_VECTOR_ADDRESS
	void Remapped_Low_ISR (void)
	{
	     _asm goto YourLowPriorityISRCode _endasm
	}
	
	#if defined(PROGRAMMABLE_WITH_USB_HID_BOOTLOADER)||defined(PROGRAMMABLE_WITH_USB_MCHPUSB_BOOTLOADER)
	//Note: If this project is built while one of the bootloaders has
	//been defined, but then the output hex file is not programmed with
	//the bootloader, addresses 0x08 and 0x18 would end up programmed with 0xFFFF.
	//As a result, if an actual interrupt was enabled and occured, the PC would jump
	//to 0x08 (or 0x18) and would begin executing "0xFFFF" (unprogrammed space).  This
	//executes as nop instructions, but the PC would eventually reach the REMAPPED_RESET_VECTOR_ADDRESS
	//(0x1000 or 0x800, depending upon bootloader), and would execute the "goto _startup".  This
	//would effective reset the application.
	
	//To fix this situation, we should always deliberately place a 
	//"goto REMAPPED_HIGH_INTERRUPT_VECTOR_ADDRESS" at address 0x08, and a
	//"goto REMAPPED_LOW_INTERRUPT_VECTOR_ADDRESS" at address 0x18.  When the output
	//hex file of this project is programmed with the bootloader, these sections do not
	//get bootloaded (as they overlap the bootloader space).  If the output hex file is not
	//programmed using the bootloader, then the below goto instructions do get programmed,
	//and the hex file still works like normal.  The below section is only required to fix this
	//scenario.
	#pragma code HIGH_INTERRUPT_VECTOR = 0x08
	void High_ISR (void)
	{
	     _asm goto REMAPPED_HIGH_INTERRUPT_VECTOR_ADDRESS _endasm
	}
	#pragma code LOW_INTERRUPT_VECTOR = 0x18
	void Low_ISR (void)
	{
	     _asm goto REMAPPED_LOW_INTERRUPT_VECTOR_ADDRESS _endasm
	}
	#endif	//end of "#if defined(PROGRAMMABLE_WITH_USB_HID_BOOTLOADER)||defined(PROGRAMMABLE_WITH_USB_LEGACY_CUSTOM_CLASS_BOOTLOADER)"

	#pragma code
	
	
	//These are your actual interrupt handling routines.
	#pragma interrupt YourHighPriorityISRCode
	void YourHighPriorityISRCode()
	{
		//Check which interrupt flag caused the interrupt.
		//Service the interrupt
		//Clear the interrupt flag
		//Etc.
		BYTE fi;

        #if defined(USB_INTERRUPT)
	        USBDeviceTasks();
        #endif
	
		if(INTCONbits.TMR0IF == 1)
		{	// takes 0.3-0.4 ms
			INTCONbits.TMR0IF = 0;
			TMR0L = WRITE_TIMER0_COUNT_L;
			TMR0H = WRITE_TIMER0_COUNT_H;

			output_duty_count++;
			if(output_duty_count >= LED_MAX_DUTY)
			{
				output_duty_count = 0;
				for(fi = 0; fi < OUTPUT_NUM; fi++)
				{
					LED_Out_Duty_fix[fi] = LED_Out_Duty[fi];
				}
			}
			// PWM output: OFF if the counter >= duty, otherwise ON (every 0.1 ms, 100 steps = 10 ms period)
			// (Ver005 called set_LED(); writing the pins directly saves ROM and time)
			OUTPUT1 = (output_duty_count >= LED_Out_Duty_fix[0]) ? OUTPUT_OFF : OUTPUT_ON;
			OUTPUT2 = (output_duty_count >= LED_Out_Duty_fix[1]) ? OUTPUT_OFF : OUTPUT_ON;
			OUTPUT3 = (output_duty_count >= LED_Out_Duty_fix[2]) ? OUTPUT_OFF : OUTPUT_ON;
			OUTPUT4 = (output_duty_count >= LED_Out_Duty_fix[3]) ? OUTPUT_OFF : OUTPUT_ON;
			OUTPUT5 = (output_duty_count >= LED_Out_Duty_fix[4]) ? OUTPUT_OFF : OUTPUT_ON;
			OUTPUT6 = (output_duty_count >= LED_Out_Duty_fix[5]) ? OUTPUT_OFF : OUTPUT_ON;
		}
	}	//This return will be a "retfie fast", since this is in a #pragma interrupt section 
	#pragma interruptlow YourLowPriorityISRCode
	void YourLowPriorityISRCode()
	{
		//Check which interrupt flag caused the interrupt.
		//Service the interrupt
		//Clear the interrupt flag
		//Etc.
		char ch = 0;
		BYTE fi;
	
		if(PIR1bits.TMR1IF == 1)
		{
			PIR1bits.TMR1IF = 0;
			TMR1L = WRITE_TIMER1_COUNT_L;
			TMR1H = WRITE_TIMER1_COUNT_H;

			timer_led_time_counter++;

			init_delay_time_1s_timer++;
			if(init_delay_time_1s_timer >= 1000)
			{
				init_delay_time_1s_timer = 0;
				for(fi=0; fi<OUTPUT_NUM; fi++)
				{
					if(init_delay_time_counter[fi] > 0)
					{
						init_delay_time_counter[fi]--;
					}
				}
			}
		}
	}	//This return will be a "retfie", since this is in a #pragma interruptlow section 
#endif

#pragma code

/********************************************************************
 * Function:        void main(void)
 *
 * PreCondition:    None
 *
 * Input:           None
 *
 * Output:          None
 *
 * Side Effects:    None
 *
 * Overview:        Main program entry point.
 *
 * Note:            None
 *******************************************************************/
void main(void)
{   
    InitializeSystem();

    #if defined(USB_INTERRUPT)
        USBDeviceAttach();
    #endif

    while(1)
    {
        #if defined(USB_POLLING)
		// Check bus status and service USB interrupts.
        USBDeviceTasks(); // Interrupt or polling method.  If using polling, must call
        				  // this function periodically.  This function will take care
        				  // of processing and responding to SETUP transactions 
        				  // (such as during the enumeration process when you first
        				  // plug in).  USB hosts require that USB devices should accept
        				  // and process SETUP packets in a timely fashion.  Therefore,
        				  // when using polling, this function should be called 
        				  // frequently (such as once about every 100 microseconds) at any
        				  // time that a SETUP packet might reasonably be expected to
        				  // be sent by the host to your device.  In most cases, the
        				  // USBDeviceTasks() function does not take very long to
        				  // execute (~50 instruction cycles) before it returns.
        #endif
    				  

		// Application-specific tasks.
		// Application related code may be added here, or in the ProcessIO() function.
        ProcessIO();        
    }//end while
}//end main


/********************************************************************
 * Function:        static void InitializeSystem(void)
 *
 * PreCondition:    None
 *
 * Input:           None
 *
 * Output:          None
 *
 * Side Effects:    None
 *
 * Overview:        InitializeSystem is a centralize initialization
 *                  routine. All required USB initialization routines
 *                  are called from here.
 *
 *                  User application initialization routine should
 *                  also be called from here.                  
 *
 * Note:            None
 *******************************************************************/
static void InitializeSystem(void)
{
    ADCON1 |= 0x0F;                 // Default all pins to digital

//	The USB specifications require that USB peripheral devices must never source
//	current onto the Vbus pin.  Additionally, USB peripherals should not source
//	current on D+ or D- when the host/hub is not actively powering the Vbus line.
//	When designing a self powered (as opposed to bus powered) USB peripheral
//	device, the firmware should make sure not to turn on the USB module and D+
//	or D- pull up resistor unless Vbus is actively powered.  Therefore, the
//	firmware needs some means to detect when Vbus is being powered by the host.
//	A 5V tolerant I/O pin can be connected to Vbus (through a resistor), and
// 	can be used to detect when Vbus is high (host actively powering), or low
//	(host is shut down or otherwise not supplying power).  The USB firmware
// 	can then periodically poll this I/O pin to know when it is okay to turn on
//	the USB module/D+/D- pull up resistor.  When designing a purely bus powered
//	peripheral device, it is not possible to source current on D+ or D- when the
//	host is not actively providing power on Vbus. Therefore, implementing this
//	bus sense feature is optional.  This firmware can be made to use this bus
//	sense feature by making sure "USE_USB_BUS_SENSE_IO" has been defined in the
//	HardwareProfile.h file.    
    #if defined(USE_USB_BUS_SENSE_IO)
    tris_usb_bus_sense = INPUT_PIN; // See HardwareProfile.h
    #endif
    
//	If the host PC sends a GetStatus (device) request, the firmware must respond
//	and let the host know if the USB peripheral device is currently bus powered
//	or self powered.  See chapter 9 in the official USB specifications for details
//	regarding this request.  If the peripheral device is capable of being both
//	self and bus powered, it should not return a hard coded value for this request.
//	Instead, firmware should check if it is currently self or bus powered, and
//	respond accordingly.  If the hardware has been configured like demonstrated
//	on the PICDEM FS USB Demo Board, an I/O pin can be polled to determine the
//	currently selected power source.  On the PICDEM FS USB Demo Board, "RA2" 
//	is used for	this purpose.  If using this feature, make sure "USE_SELF_POWER_SENSE_IO"
//	has been defined in HardwareProfile.h, and that an appropriate I/O pin has been mapped
//	to it in HardwareProfile.h.
    #if defined(USE_SELF_POWER_SENSE_IO)
    tris_self_power = INPUT_PIN;	// See HardwareProfile.h
    #endif
    
    UserInit();

    USBDeviceInit();	//usb_device.c.  Initializes USB module SFRs and firmware
    					//variables to known states.
}//end InitializeSystem



/******************************************************************************
 * Function:        void UserInit(void)
 *
 * PreCondition:    None
 *
 * Input:           None
 *
 * Output:          None
 *
 * Side Effects:    None
 *
 * Overview:        This routine should take care of all of the demo code
 *                  initialization that is required.
 *
 * Note:            
 *
 *****************************************************************************/
void UserInit(void)
{
	BYTE fi,fj;
	BYTE uc_temp = 0;

//	Port settings
	LATA = 0;
	LATB = 0;
	LATC = 0;
	//PORT A ******************************************************************************************
	//all outputs b5:RA5 b4:RA4 b3:RA3 b1:RA1 b0:RA0
	//RA0 = 
	//RA1 = 
	//RA3 = 
	//RA4 =
	//RA5 =
	TRISA = 0x00;
	//PORT B ******************************************************************************************
	//all outputs b7:RB7 b6:RB6 b5:RB5 b4:RB4
	//RB4 = 
	//RB5 = output 6
	//RB6 = output 5
	//RB7 = 
	TRISB = 0x00;
	//PORT C  ******************************************************************************************
	//only RC0 is an input, all others are outputs b7:RC7 b6:RC6 b5:RC5 b4:RC4 b3:RC3 b2:RC2 b1:RC1 bit0:RC0
	//RC0 = input 1
	//RC1 = 
	//RC2 = 
	//RC3 = output 3
	//RC4 = output 2
	//RC5 = output 1
	//RC6 = output 4
	//RC7 = 
	TRISC = 0x01;

	ANSEL = 0x00;
	ANSELH = 0x00;	//all digital

	INTCON2bits.RABPU = 1;		//disable the internal pull-ups
//	INTCON2bits.RABPU = 0;	//enable the internal pull-ups
//	WPUBbits.WPUB4 = 1;
//	WPUBbits.WPUB5 = 1;
//	WPUBbits.WPUB6 = 1;
//	WPUBbits.WPUB7 = 1;

    USBOutHandle = 0;
    USBInHandle = 0;
	ReceivedDataBuffer[0] = 0;
	ToSendDataBuffer[0] = 0;

//	Timer initialization
//	Timer0
	// Timer0: high-priority interrupt every 0.1 ms (PWM). 16-bit, internal clock, no prescaler
	// Expanded from Ver005's OpenTimer0(TIMER_INT_ON & T0_16BIT & T0_SOURCE_INT & T0_PS_1_1)
	//        (same order and values as C:\MCC18\src\pmc_common\Timers\t0open.c)
	T0CON = (0x7f & (TIMER_INT_ON & T0_16BIT & T0_SOURCE_INT & T0_PS_1_1));	// configure while the timer is still stopped
	TMR0H = 0;
	TMR0L = 0;
	INTCONbits.TMR0IF = 0;
	INTCONbits.TMR0IE = 1;	// bit7 of config (TIMER_INT_ON) is 1
	T0CONbits.TMR0ON = 1;
	TMR0L = WRITE_TIMER0_COUNT_L;
	TMR0H = WRITE_TIMER0_COUNT_H;
//	Timer1
	// Timer1: low-priority interrupt every 1 ms (time counting). 16-bit read/write, internal clock, no prescaler
	// Expanded from Ver005's OpenTimer1(TIMER_INT_ON & T1_16BIT_RW & T1_SOURCE_INT & T1_OSC1EN_OFF & T1_SYNC_EXT_OFF & T1_PS_1_1)
	//        (same order and values as the TMR_V2 version in C:\MCC18\src\pmc_common\Timers\t1open.c)
	T1CON = (0x7e & (TIMER_INT_ON & T1_16BIT_RW & T1_SOURCE_INT & T1_OSC1EN_OFF & T1_SYNC_EXT_OFF & T1_PS_1_1));
	T1CONbits.RD16 = 1;	// bit6 of config (T1_16BIT_RW) is 1
	TMR1H = 0;
	TMR1L = 0;
	PIR1bits.TMR1IF = 0;
	PIE1bits.TMR1IE = 1;	// bit7 of config (TIMER_INT_ON) is 1
	T1CONbits.TMR1ON = 1;
	TMR1L = WRITE_TIMER1_COUNT_L;
	TMR1H = WRITE_TIMER1_COUNT_H;
//	Timer2 (TMR2)
	T2CON = 0x04;

	// EEPROM
	// Load the output settings (eeprom_data[6][9] is 54 contiguous bytes, so one loop reads it all)
	for(fi = 0; fi < (OUTPUT_NUM * EEPROM_DATA_SIZE); fi++)
	{
		((BYTE *)eeprom_data)[fi] = ReadEEPROM(EEPROM_ADR_OUTPUT_TOP_ADR + fi);
	}
	// Validate (an output whose type is out of range is reset to 'not set')
	for(fi = 0; fi < OUTPUT_NUM; fi++)
	{
		if(eeprom_data[fi][TYPE_INDEX] > OUTPUT_TYPE_MAX)
		{
			eeprom_data[fi][TYPE_INDEX] = OUTPUT_TYPE_NONE;
			for(fj = (TYPE_INDEX+1); fj < EEPROM_DATA_SIZE; fj++)
			{
				eeprom_data[fi][fj] = 0;
			}
		}
	}
	// Load the input setting
	uc_temp = ReadEEPROM(EEPROM_ADR_INPUT_TOP_ADR);
	if(uc_temp > INPUT_TYPE_MAX)
	{	// validate
		uc_temp = INPUT_TYPE_NONE;
	}
	eeprom_data_sw = uc_temp;
	

//	Start interrupts
	RCONbits.IPEN = 1;		//enable interrupt priority levels
//	INTCON2bits.TMR0IP = 0;	//Timer0 as a low-priority interrupt
	INTCON2bits.TMR0IP = 1;	//Timer0 as a high-priority interrupt
	INTCONbits.TMR0IE = 1;	//enable the Timer0 interrupt
	IPR1bits.TMR1IP = 0;	//Timer1 as a low-priority interrupt
//	IPR1bits.TMR1IP = 1;	//Timer1 as a high-priority interrupt
	PIE1bits.TMR1IE = 1;	//enable the Timer1 interrupt
	INTCONbits.GIEL = 1;	//enable low-priority interrupts
//	INTCONbits.GIEH = 1;	//enable high-priority interrupts
	INTCONbits.GIE = 1;

	// request a buffer clear
	buffur_clear_flag = 1;

}//end UserInit


/********************************************************************
 * Function:        void ProcessIO(void)
 *	
 * PreCondition:    None
 *
 * Input:           None
 *
 * Output:          None
 *
 * Side Effects:    None
 *
 * Overview:        This function is a place holder for other user
 *                  routines. It is a mixture of both USB and
 *                  non-USB tasks.
 *
 * Note:            None
 *******************************************************************/
void ProcessIO(void)
{
	char tmp;
	BYTE b_tmp;
	BYTE light_count_check;

//LATBbits.LATB7 = ~LATBbits.LATB7;

	Switch_Input();

	// count the time here so that all channels stay in sync
	b_tmp = timer_led_time_counter - timer_led_time_counter_pre;
	for(pio_fi=0;pio_fi<OUTPUT_NUM;pio_fi++)
	{
		led_time_counter[pio_fi] += b_tmp;
	}
	if(timer_led_time_counter > 250)
	{
		timer_led_time_counter = 0;
	}
	timer_led_time_counter_pre = timer_led_time_counter;
	
	// check the input (switch)
	switch(eeprom_data_sw)
	{
		case INPUT_TYPE_NONE:
			sw_led_on_status = 1;
			break;
		case INPUT_TYPE_ON:
			if(sw_now_fix == N_ON)
			{
				sw_led_on_status = 1;
			}
			else
			{
				buffur_clear_flag = 1;
				sw_led_on_status = 0;
			}
			break;
		case INPUT_TYPE_OFF:
			if(sw_now_fix == N_OFF)
			{
				sw_led_on_status = 1;
			}
			else
			{
				buffur_clear_flag = 1;
				sw_led_on_status = 0;
			}
			break;
	}

	// clear the buffers
	if(buffur_clear_flag == 1)
	{
		buffur_clear_flag = 0;

		init_delay_time_1s_timer = 0;

		for(pio_fi=0;pio_fi<OUTPUT_NUM;pio_fi++)
		{
			led_on_loop_counter[pio_fi] = 0;
			led_time_counter[pio_fi] = 0;
			led_para_update_flag[pio_fi] = 0;
			led_on_flash_counter[pio_fi] = 0;
			init_delay_time_counter[pio_fi] = eeprom_data[EEPROM_ADR_OUTPUT_TOP+pio_fi][INIT_DELAY_INDEX];
		}
	}
	

	// outputs
	for(pio_fi = 0; pio_fi < OUTPUT_NUM; pio_fi++)
	{
		// copy this channel's EEPROM data (saves ROM)
		for(pio_fj = 0; pio_fj < EEPROM_DATA_SIZE; pio_fj++)
		{
			eeprom_data_cp[pio_fj] = eeprom_data[EEPROM_ADR_OUTPUT_TOP+pio_fi][pio_fj];
		}

		// Load this channel's state into the work variables (ch_*, access RAM). Smaller ROM than reading [pio_fi] every time
		ch_time = led_time_counter[pio_fi];
		ch_loop = led_on_loop_counter[pio_fi];
		ch_upd = led_para_update_flag[pio_fi];
		ch_flash = led_on_flash_counter[pio_fi];
		ch_interval = led_time_interval_counter[pio_fi];
		ch_dspeed = led_duty_speed[pio_fi];
		ch_ftime = led_flash_time_counter[pio_fi];
		ch_minrand = LED_Out_Duty_min_random[pio_fi];

		// light check
		light_count_check = 0;
		if(init_delay_time_counter[pio_fi] == 0)
		{	// the initial delay has elapsed

			// check the number of times lit
			if(eeprom_data_cp[NUM_INDEX] == 0 
				|| ch_loop < eeprom_data_cp[NUM_INDEX])
			{	// light
				light_count_check = 1;
			}
		}
		else
		{
			ch_loop = 0;
			ch_time = 0;
			ch_upd = 0;
			ch_flash = 0;
		}

		// check the 'light' checkbox
		if((led_on_checkbox & (0x01 << pio_fi)) == 0)
		{
			light_count_check = 0;
		}

		if(sw_led_on_status == 0 || light_count_check == 0)
		{
			LED_Out_Duty[pio_fi] = 0;
		}

		if(sw_led_on_status == 1 && light_count_check == 1)
		{
			switch(eeprom_data_cp[TYPE_INDEX])
			{
				case OUTPUT_TYPE_NONE:
					LED_Out_Duty[pio_fi] = 0;
					break;
				case OUTPUT_TYPE_ON:
						// brightness
						b_para1 = eeprom_data_cp[BRIGHTNESS_INDEX];
						LED_Out_Duty[pio_fi] = LED_duty_from_index();
					break;
				case OUTPUT_TYPE_BLINK:
						// on time
						LED_load_on_off_time();	// w_para1 = VALUE2:VALUE1, w_para2 = VALUE4:VALUE3
						// brightness
						b_para1 = eeprom_data_cp[BRIGHTNESS_INDEX];
	
						if(ch_time <= w_para1)
						{
							LED_Out_Duty[pio_fi] = LED_duty_from_index();
						}
						else if(ch_time < (w_para1+w_para2))
						{
							LED_Out_Duty[pio_fi] = 0;
						}
						else
						{
							LED_cycle_end();
						}
					break;
				case OUTPUT_TYPE_SLOW_BLINK:
						// fade time
						LED_load_on_off_time();	// w_para1 = VALUE2:VALUE1, w_para2 = VALUE4:VALUE3
						// brightness
						b_para1 = eeprom_data_cp[BRIGHTNESS_INDEX];
		
						if(ch_time <= w_para1)
						{
							b_para1 = LED_duty_cal();
							LED_Out_Duty[pio_fi] = b_para1;
						}
						else if(ch_time < (w_para1+w_para2))
						{
							LED_Out_Duty[pio_fi] = 0;
						}
						else
						{
							LED_cycle_end();
						}
					break;
				case OUTPUT_TYPE_CANDLE:
						// strength (brightness)
						b_para1 = eeprom_data_cp[BRIGHTNESS_INDEX] * SETUP_VAL_STRENGTH_BRIGHTNESS_MUL;
						// get the duty
						duty_max = LED_duty_from_index();
	
						// count check
							// speed
							b_para2 = eeprom_data_cp[VALUE1_INDEX];
							if(b_para2 < SETUP_VAL_SPEED_MIN || SETUP_VAL_SPEED_MAX < b_para2)
							{
								b_para2 = SETUP_VAL_SPEED_DEFAULT;
							}
	
							// choose a random cycle
							if(ch_upd == 0)
							{
								ch_upd = 1;
	
								w_para1 = CANDLE_OUTPUT_INTERVAL - (CANDLE_OUTPUT_INTERVAL_SPEED * b_para2);
								w_para2 = (((TMR2 % 10) + 1) * (10 * (SETUP_VAL_SPEED_MAX - b_para2 + 1)));
								ch_interval = (w_para1 + w_para2);
								ch_minrand = (TMR2 % duty_max) + 1;
								w_tmp1 = (((TMR2 % 10) + 1) * 20);
								ch_dspeed = CANDLE_OUTPUT_DUTY_SPEED + (w_tmp1 * (SETUP_VAL_SPEED_MAX - b_para2 + 1));
							}
	
							if(ch_time <= ch_dspeed)
							{
								w_tmp1 = ch_dspeed / 3;
								duty_diff = (duty_max - ch_minrand);
								if(ch_time <= w_tmp1)
								{	// gradually darker
									b_tmp = (BYTE)((ch_time * duty_diff) / w_tmp1);
									b_para1 = duty_max - b_tmp;
								}
								else
								{	// gradually brighter
									w_tmp3 = ch_time - w_tmp1;
									b_tmp = (BYTE)((w_tmp3 * duty_diff) / w_tmp1);
									b_para1 = duty_max - (duty_diff - b_tmp);
								}
	
								if(b_para1 > LED_MAX_DUTY)
								{
									LED_Out_Duty[pio_fi] = LED_MAX_DUTY;
								}
								else
								{
									LED_Out_Duty[pio_fi] = b_para1;
								}
							}
							else if(ch_time < ch_interval)
							{
								LED_Out_Duty[pio_fi] = duty_max;
							}
							else
							{
								LED_cycle_end();
	
								ch_upd = 0;
							}
					break;
				case OUTPUT_TYPE_FLUORESCENT_LAMP:	// fluorescent lamp
						// brightness
						b_para1 = eeprom_data_cp[BRIGHTNESS_INDEX];
						// get the duty
						duty_max = LED_duty_from_index();
	
						// check the number of times lit
							// frequency
							b_para2 = eeprom_data_cp[VALUE1_INDEX];
							if(b_para2 < SETUP_VAL_FREQUENCY_MIN || SETUP_VAL_FREQUENCY_MAX < b_para2)
							{
								b_para2 = SETUP_VAL_FREQUENCY_DEFAULT;
							}
	
							// choose a random cycle
							if(ch_upd == 0)
							{
								ch_upd = 1;
	
								w_para1 = FLUORESCENT_LAMP_OUTPUT_INTERVAL - (FLUORESCENT_LAMP_OUTPUT_INTERVAL_SPEED * b_para2);
								w_para2 = ((((TMR2 % 30) + 1) / b_para2) * 100);
								ch_interval = (w_para1 + w_para2);
	
								ch_flash = (TMR2 % 5);
								ch_ftime = ((TMR2 % 50) + 1) * 10;
							}
	
							if(ch_time <= ch_ftime)
							{
								w_tmp1 = ch_ftime / 2;
								if(ch_time <= w_tmp1)
								{	// on
									LED_Out_Duty[pio_fi] = duty_max;
								}
								else
								{	// off
									LED_Out_Duty[pio_fi] = 0;
								}
							}
							else if(ch_time < ch_interval)
							{
								if(ch_flash > 0)
								{
									ch_flash--;
									ch_ftime = ((TMR2 % 10) + 1) * 100;
									ch_time = 0;
								}
								LED_Out_Duty[pio_fi] = 1;
							}
							else
							{
								LED_cycle_end();
	
								ch_upd = 0;
							}
					break;
				case OUTPUT_TYPE_MUZZLE_FLASH:
						// brightness
						b_para1 = eeprom_data_cp[BRIGHTNESS_INDEX];
						// get the duty
						duty_max = LED_duty_from_index();
	
						// check the number of times lit
						if(light_count_check == 1)
						{
							// set the parameters
							if(ch_upd == 0)
							{
								ch_upd = 1;
	
								// number of shots
								ch_flash = eeprom_data_cp[VALUE1_INDEX] - 1;
								// interval between shots in a burst
								w_para1 = eeprom_data_cp[VALUE3_INDEX];
								w_para1 = (w_para1 << 8) + eeprom_data_cp[VALUE2_INDEX];
								ch_interval = w_para1;
								// interval between bursts
								w_para1 = eeprom_data_cp[VALUE5_INDEX];
								w_para1 = (w_para1 << 8) + eeprom_data_cp[VALUE4_INDEX];
								ch_dspeed = w_para1 + MUZZLE_FLASH_OUTPUT_DUTY_SPEED;
								// on time
								ch_ftime = MUZZLE_FLASH_OUTPUT_DUTY_SPEED;
								if(ch_ftime > ch_interval)
								{
									ch_ftime = ch_interval;
								}
							}
	
							if(ch_time <= ch_ftime)
							{
								w_tmp1 = ch_ftime / 2;
								if(ch_time <= w_tmp1)
								{	// on
									LED_Out_Duty[pio_fi] = duty_max;
								}
								else
								{	// off
									LED_Out_Duty[pio_fi] = 0;
								}
							}
							else if(ch_flash > 0)
							{
								if(ch_time >= ch_interval)
								{
									ch_flash--;
									ch_time = 0;
								}
							}
							else if(ch_time < ch_dspeed)
							{
								LED_Out_Duty[pio_fi] = 0;
							}
							else
							{
								LED_cycle_end();
	
								ch_upd = 0;
							}
						}
					break;
				case OUTPUT_TYPE_ROTATIONG_LIGHT:
					if(pio_fi == 0 || pio_fi == 3)
					{
							// check the number of times lit
								// set the parameters
								if(ch_upd == 0)
								{
									ch_upd = 1;
		
									LED_Out_Duty[pio_fi] = 0;
									LED_Out_Duty[pio_fi+1] = 0;
									LED_Out_Duty[pio_fi+2] = 0;
								}
	
								// brightness
								b_para1 = eeprom_data_cp[BRIGHTNESS_INDEX];
								// speed
								b_para2 = eeprom_data_cp[VALUE1_INDEX];
								w_para1 = 100 + ((WORD)100 * (SETUP_VAL_SPEED_MAX - b_para2));
								w_para2 = 0;
		
								if(ch_time <= w_para1)
								{
									b_para1 = LED_duty_cal();
									LED_Out_Duty[pio_fi+ch_flash] = b_para1;
								}
								else if(ch_time < (w_para1+w_para2))
								{
									LED_Out_Duty[pio_fi+ch_flash] = 0;
								}
								else
								{
									ch_time = 0;
	
									ch_flash++;
									if(ch_flash >= 3)
									{
										ch_flash = 0;
	
										if(ch_loop < 0xFF)
										{
											ch_loop++;
										}
									}
								}
					}
					break;
			}
		}
		else
		{
			if(eeprom_data_cp[TYPE_INDEX] == OUTPUT_TYPE_ROTATIONG_LIGHT && (pio_fi == 0 || pio_fi == 3))
			{
				LED_Out_Duty[pio_fi] = 0;
				LED_Out_Duty[pio_fi+1] = 0;
				LED_Out_Duty[pio_fi+2] = 0;
			}
		}

		// write the work variables (ch_*) back
		led_time_counter[pio_fi] = ch_time;
		led_on_loop_counter[pio_fi] = ch_loop;
		led_para_update_flag[pio_fi] = ch_upd;
		led_on_flash_counter[pio_fi] = ch_flash;
		led_time_interval_counter[pio_fi] = ch_interval;
		led_duty_speed[pio_fi] = ch_dspeed;
		led_flash_time_counter[pio_fi] = ch_ftime;
		LED_Out_Duty_min_random[pio_fi] = ch_minrand;
	}


    // User Application USB tasks
    if((USBDeviceState < CONFIGURED_STATE)||(USBSuspendControl==1)) return;

//---------------------------------------------------------------------
//	USB data communication
    if(!HIDRxHandleBusy(USBOutHandle))				//Check if data was received from the host.
    {
        switch(ReceivedDataBuffer[0])
        {
            case 0x56: // V=0x56 Get Firmware version
                ToSendDataBuffer[0] = 0x56;				// the reply starts with the command number, followed by the version string (c_version, VERSION_STR_LEN chars) and NUL
				
				for( pio_fi = 0; pio_fi < VERSION_STR_LEN; pio_fi++ )
				{
					ToSendDataBuffer[pio_fi+1] = c_version[pio_fi];
				}
				// terminate with NUL
				ToSendDataBuffer[pio_fi+1] = 0x00;

                CMD_send_reply();
                break;
			case 0x30:	// read the settings
				ToSendDataBuffer[0] = 0x30;
				ToSendDataBuffer[1] = 0x00;

				// output settings (eeprom_data[6][9] is 54 contiguous bytes, so one loop copies it all)
				for(pio_fi = 0; pio_fi < (OUTPUT_NUM * EEPROM_DATA_SIZE); pio_fi++)
				{
					ToSendDataBuffer[1 + pio_fi] = ((BYTE *)eeprom_data)[pio_fi];
				}
				b_tmp = 1 + (OUTPUT_NUM * EEPROM_DATA_SIZE);
				// input setting
				ToSendDataBuffer[b_tmp++] = eeprom_data_sw;
				// LED 'light' checkboxes
				ToSendDataBuffer[b_tmp++] = led_on_checkbox;

                CMD_send_reply();
                break;
			case 0x31:	// write the input setting
				ToSendDataBuffer[0] = 0x31;
				ToSendDataBuffer[1] = 0x00;

				if(CMD_magic_ok())
				{
					if(ReceivedDataBuffer[6] <= INPUT_TYPE_MAX)
					{
						eeprom_data_sw = ReceivedDataBuffer[6];
						WriteEEPROM(EEPROM_ADR_INPUT_TOP_ADR, eeprom_data_sw);
					}
					else
					{
						ToSendDataBuffer[1] = 0xFF;	// NG
					}
				}
				else
				{
					ToSendDataBuffer[1] = 0xFF;	// NG
				}

                CMD_send_reply();
                break;
			case 0x32:	// write one output's setting
				ToSendDataBuffer[0] = 0x32;
				ToSendDataBuffer[1] = 0x00;

				if(CMD_magic_ok())
				{
					if(ReceivedDataBuffer[6] < OUTPUT_NUM && ReceivedDataBuffer[7] <= OUTPUT_TYPE_MAX)
					{
						for(pio_fi = 0; pio_fi < EEPROM_DATA_SIZE; pio_fi++)
						{
							eeprom_data[EEPROM_ADR_OUTPUT_TOP+ReceivedDataBuffer[6]][pio_fi] = ReceivedDataBuffer[7+pio_fi];
							WriteEEPROM(EEPROM_ADR_OUTPUT_TOP_ADR+((EEPROM_ADR_OUTPUT_TOP+ReceivedDataBuffer[6])*EEPROM_DATA_SIZE)+pio_fi, ReceivedDataBuffer[7+pio_fi]);
						}
						// set the LED 'light' checkboxes
						led_on_checkbox = ReceivedDataBuffer[7+EEPROM_DATA_SIZE];

						buffur_clear_flag = 1;
					}
					else
					{
						ToSendDataBuffer[1] = 0xFF;	// NG
					}
				}
				else
				{
					ToSendDataBuffer[1] = 0xFF;	// NG
				}

                CMD_send_reply();
                break;
			case 0x55:	//soft reset (also used to enter the bootloader for a firmware update)
				UCONbits.SUSPND = 0;		//Disable USB module
				UCON = 0x00;				//Disable USB module
				for(pio_fi = 0; pio_fi < 0xFF; pio_fi++)
				{
					WREG = 0xFF;
					while(WREG)
					{
						WREG--;
						_asm
						bra	0	//Equivalent to bra $+2, which takes half as much code as 2 nop instructions
						bra	0	//Equivalent to bra $+2, which takes half as much code as 2 nop instructions
						_endasm	
					}
				}
				Reset();
				break;
        }
         //Re-arm the OUT endpoint for the next packet
        USBOutHandle = HIDRxPacket(HID_EP4,(BYTE*)&ReceivedDataBuffer,64);
    }
}

// Send the reply to a USB command
//   in: ToSendDataBuffer (64 bytes)  out: USBInHandle
//   Not sent while the previous transfer is still busy (same as Ver005)
void CMD_send_reply(void)
{
	if(!HIDTxHandleBusy(USBInHandle))
	{
		USBInHandle = HIDTxPacket(HID_EP4,(BYTE*)&ToSendDataBuffer[0],64);
	}
}

// Check the key 55 AA FF AA 55 of the setting-write commands (0x31 / 0x32)
//   in: ReceivedDataBuffer[1]-[5]  returns: 1 if correct, 0 otherwise
BYTE CMD_magic_ok(void)
{
	if(ReceivedDataBuffer[1] == 0x55
		&& ReceivedDataBuffer[2] == 0xAA
		&& ReceivedDataBuffer[3] == 0xFF
		&& ReceivedDataBuffer[4] == 0xAA
		&& ReceivedDataBuffer[5] == 0x55)
	{
		return 1;
	}
	return 0;
}

// Convert a brightness step to a duty value (0-100)
//   in: b_para1 (index into LED_DUTY_TABLE)  returns: duty; LED_MAX_DUTY if outside the table
BYTE LED_duty_from_index(void)
{
	if(b_para1 < LED_DUTY_TABLE_NUM)
	{
		return LED_DUTY_TABLE[b_para1];
	}
	return LED_MAX_DUTY;
}

// Read the time parameters of blink / slow blink
//   in: eeprom_data_cp  out: w_para1 = on (fade) time ms (VALUE2:VALUE1), w_para2 = off time ms (VALUE4:VALUE3)
void LED_load_on_off_time(void)
{
	w_para1 = eeprom_data_cp[VALUE2_INDEX];
	w_para1 = (w_para1 << 8) + eeprom_data_cp[VALUE1_INDEX];
	w_para2 = eeprom_data_cp[VALUE4_INDEX];
	w_para2 = (w_para2 << 8) + eeprom_data_cp[VALUE3_INDEX];
}

// End of one cycle: count the number of times lit (max 0xFF) and reset the elapsed time
//   in/out: ch_loop, ch_time
void LED_cycle_end(void)
{
	if(ch_loop < 0xFF)
	{
		ch_loop++;
	}
	ch_time = 0;
}

// Duty for slow blink / rotating beacon (first half gradually brighter, second half gradually darker)
//   in: b_para1 (brightness step), w_para1 (one fade period, ms), ch_time (elapsed time, ms)  returns: duty
//   work variables: dc_* (Ver005 received these as arguments)
BYTE LED_duty_cal(void)
{
	dc_out = LED_duty_from_index();

	dc_w1 = w_para1 / 2;
	if(dc_w1 > 0)
	{
		dc_first_half = (ch_time <= dc_w1);

		// avoid overflow
		dc_w2 = dc_w1 / 50;
		if(dc_w2 > 0)
		{
			dc_w1 = dc_w1 / dc_w2;
			dc_w3 = ch_time / dc_w2;
		}
		else
		{
			dc_w3 = ch_time;
		}

		if(dc_first_half)
		{	// gradually brighter
			dc_out = (BYTE)((dc_out * dc_w3 / dc_w1) & 0xFF);
		}
		else
		{	// gradually darker
			dc_w2 = dc_w1 - (dc_w3 - dc_w1);
			dc_out = (BYTE)((dc_out * dc_w2 / dc_w1) & 0xFF);
		}
	}

	if(dc_out > LED_MAX_DUTY)
	{
		dc_out = LED_MAX_DUTY;
	}
	return dc_out;
}



// ******************************************************************************************************
// ************** USB Callback Functions ****************************************************************
// ******************************************************************************************************
// The USB firmware stack will call the callback functions USBCBxxx() in response to certain USB related
// events.  For example, if the host PC is powering down, it will stop sending out Start of Frame (SOF)
// packets to your device.  In response to this, all USB devices are supposed to decrease their power
// consumption from the USB Vbus to <2.5mA each.  The USB module detects this condition (which according
// to the USB specifications is 3+ms of no bus activity/SOF packets) and then calls the USBCBSuspend()
// function.  You should modify these callback functions to take appropriate actions for each of these
// conditions.  For example, in the USBCBSuspend(), you may wish to add code that will decrease power
// consumption from Vbus to <2.5mA (such as by clock switching, turning off LEDs, putting the
// microcontroller to sleep, etc.).  Then, in the USBCBWakeFromSuspend() function, you may then wish to
// add code that undoes the power saving things done in the USBCBSuspend() function.

// The USBCBSendResume() function is special, in that the USB stack will not automatically call this
// function.  This function is meant to be called from the application firmware instead.  See the
// additional comments near the function.

/*******************************************************************
 * Function:        void USBCBCheckOtherReq(void)
 *
 * PreCondition:    None
 *
 * Input:           None
 *
 * Output:          None
 *
 * Side Effects:    None
 *
 * Overview:        When SETUP packets arrive from the host, some
 * 					firmware must process the request and respond
 *					appropriately to fulfill the request.  Some of
 *					the SETUP packets will be for standard
 *					USB "chapter 9" (as in, fulfilling chapter 9 of
 *					the official USB specifications) requests, while
 *					others may be specific to the USB device class
 *					that is being implemented.  For example, a HID
 *					class device needs to be able to respond to
 *					"GET REPORT" type of requests.  This
 *					is not a standard USB chapter 9 request, and 
 *					therefore not handled by usb_device.c.  Instead
 *					this request should be handled by class specific 
 *					firmware, such as that contained in usb_function_hid.c.
 *
 * Note:            None
 *******************************************************************/
void USBCBCheckOtherReq(void)
{
    USBCheckHIDRequest();
}//end


/*******************************************************************
 * Function:        void USBCBInitEP(void)
 *
 * PreCondition:    None
 *
 * Input:           None
 *
 * Output:          None
 *
 * Side Effects:    None
 *
 * Overview:        This function is called when the device becomes
 *                  initialized, which occurs after the host sends a
 * 					SET_CONFIGURATION (wValue not = 0) request.  This 
 *					callback function should initialize the endpoints 
 *					for the device's usage according to the current 
 *					configuration.
 *
 * Note:            None
 *******************************************************************/
void USBCBInitEP(void)
{
    //enable the HID endpoint
    USBEnableEndpoint(HID_EP4,USB_OUT_ENABLED|USB_IN_ENABLED|USB_HANDSHAKE_ENABLED|USB_DISALLOW_SETUP);
}

/*******************************************************************
 * Function:        BOOL USER_USB_CALLBACK_EVENT_HANDLER(
 *                        USB_EVENT event, void *pdata, WORD size)
 *
 * PreCondition:    None
 *
 * Input:           USB_EVENT event - the type of event
 *                  void *pdata - pointer to the event data
 *                  WORD size - size of the event data
 *
 * Output:          None
 *
 * Side Effects:    None
 *
 * Overview:        This function is called from the USB stack to
 *                  notify a user application that a USB event
 *                  occured.  This callback is in interrupt context
 *                  when the USB_INTERRUPT option is selected.
 *
 * Note:            None
 *******************************************************************/
BOOL USER_USB_CALLBACK_EVENT_HANDLER(USB_EVENT event, void *pdata, WORD size)
{
    switch(event)
    {
        case EVENT_CONFIGURED: 
            USBCBInitEP();
            break;
        case EVENT_EP0_REQUEST:
            USBCBCheckOtherReq();
            break;
        case EVENT_TRANSFER:
            Nop();
            break;
        default:
            break;
    }      
    return TRUE; 
}

/** EOF main.c *************************************************/
#endif
