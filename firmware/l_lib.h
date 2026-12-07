#ifndef L_LIB_H
#define L_LIB_H

#include "GenericTypeDefs.h"

// switch input
#define SW_NUM				1		// number of switch inputs
#define	INPUT1_IDX			0
#define SW_ON_DEBOUNCE_TIME		20		// switch ON debounce count (main-loop passes)
#define SW_OFF_DEBOUNCE_TIME	20		// switch OFF debounce count (main-loop passes)
extern BYTE sw_now_fix;
extern BYTE sw_now_fix_pre;
extern BYTE sw_press_on_cnt;
extern BYTE sw_press_off_cnt;

extern void Switch_Input(void);

#endif// L_LIB_H

