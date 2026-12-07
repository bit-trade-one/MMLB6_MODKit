//	EEPROM read/write library
//		2010/08/11	first version
#include <p18f14k50.h>
#include "eeprom.h"


unsigned char ReadEEPROM(int adr)
{
	EEADR = adr;
	EECON1 = 0x00;
	EECON1bits.RD = 1;
	return(EEDATA);
}

unsigned char WriteEEPROM(int adr,unsigned char data)
{
	unsigned char uc_ret = 0;
	
	if(EECON1bits.WR == 0)
	{
		EEADR = adr;
		EEDATA = data;
		EECON1 = 0x04;
		EECON2 = 0x55;
		EECON2 = 0xAA;
		EECON1bits.WR = 1;
	}
	else
	{
		uc_ret = 1;
	}	
	while(EECON1bits.WR);
	return uc_ret;
}


