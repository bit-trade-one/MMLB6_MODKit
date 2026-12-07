//-------------------------------------------------------------------------------------------------------------------------------------------------------------------
//-------------------------------------------------------BEGIN CUT AND PASTE BLOCK-----------------------------------------------------------------------------------
/********************************************************************
 FileName:		Form1.cs
 Dependencies:	When compiled, needs .NET framework 2.0 redistributable to run.
 Hardware:		Need a free USB port to connect USB peripheral device
				programmed with appropriate Generic HID firmware.  VID and
				PID in firmware must match the VID and PID in this
				program.
 Compiler:  	Microsoft Visual C# 2005 Express Edition (or better)
 Company:		Microchip Technology, Inc.

 Software License Agreement:

 The software supplied herewith by Microchip Technology Incorporated
 (the "Company") for its PIC(R) Microcontroller is intended and
 supplied to you, the Company's customer, for use solely and
 exclusively with Microchip PIC Microcontroller products. The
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
 File Description:

 Change History:
  Rev   Date         Description
  2.5a	07/17/2009	 Initial Release.  Ported from HID PnP Demo
                     application source, which was originally 
                     written in MSVC++ 2005 Express Edition.
********************************************************************
NOTE:	All user made code contained in this project is in the Form1.cs file.
		All other code and files were generated automatically by either the
		new project wizard, or by the development environment (ex: code is
		automatically generated if you create a new button on the form, and
		then double click on it, which creates a click event handler
		function).  User developed code (code not developed by the IDE) has
        been marked in "cut and paste blocks" to make it easier to identify.
********************************************************************/

//NOTE: In order for this program to "find" a USB device with a given VID and PID, 
//both the VID and PID in the USB device descriptor (in the USB firmware on the 
//microcontroller), as well as in this PC application source code, must match.
//To change the VID/PID in this PC application source code, scroll down to the 
//CheckIfPresentAndGetUSBDevicePath() function, and change the line that currently
//reads:

//   String DeviceIDToFind = "Vid_04d8&Pid_003f";


//NOTE 2: This C# program makes use of several functions in setupapi.dll and
//other Win32 DLLs.  However, one cannot call the functions directly in a 
//32-bit DLL if the project is built in "Any CPU" mode, when run on a 64-bit OS.
//When configured to build an "Any CPU" executable, the executable will "become"
//a 64-bit executable when run on a 64-bit OS.  On a 32-bit OS, it will run as 
//a 32-bit executable, and the pointer sizes and other aspects of this 
//application will be compatible with calling 32-bit DLLs.

//Therefore, on a 64-bit OS, this application will not work unless it is built in
//"x86" mode.  When built in this mode, the exectuable always runs in 32-bit mode
//even on a 64-bit OS.  This allows this application to make 32-bit DLL function 
//calls, when run on either a 32-bit or 64-bit OS.

//By default, on a new project, C# normally wants to build in "Any CPU" mode.  
//To switch to "x86" mode, open the "Configuration Manager" window.  In the 
//"Active solution platform:" drop down box, select "x86".  If this option does
//not appear, select: "<New...>" and then select the x86 option in the 
//"Type or select the new platform:" drop down box.  

//-------------------------------------------------------END CUT AND PASTE BLOCK-------------------------------------------------------------------------------------
//-------------------------------------------------------------------------------------------------------------------------------------------------------------------



using System;
using System.IO;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;


namespace LED_Controller_for_Models_CT
{
    public partial class Form1 : Form
    {

        //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
        //-------------------------------------------------------BEGIN CUT AND PASTE BLOCK-----------------------------------------------------------------------------------

        //Constant definitions from setupapi.h, which we aren't allowed to include directly since this is C#
        internal const uint DIGCF_PRESENT = 0x02;
        internal const uint DIGCF_DEVICEINTERFACE = 0x10;
        //Constants for CreateFile() and other file I/O functions
        internal const short FILE_ATTRIBUTE_NORMAL = 0x80;
        internal const short INVALID_HANDLE_VALUE = -1;
        internal const uint GENERIC_READ = 0x80000000;
        internal const uint GENERIC_WRITE = 0x40000000;
        internal const uint CREATE_NEW = 1;
        internal const uint CREATE_ALWAYS = 2;
        internal const uint OPEN_EXISTING = 3;
        internal const uint FILE_SHARE_READ = 0x00000001;
        internal const uint FILE_SHARE_WRITE = 0x00000002;
        //Constant definitions for certain WM_DEVICECHANGE messages
        internal const uint WM_DEVICECHANGE = 0x0219;
        internal const uint DBT_DEVICEARRIVAL = 0x8000;
        internal const uint DBT_DEVICEREMOVEPENDING = 0x8003;
        internal const uint DBT_DEVICEREMOVECOMPLETE = 0x8004;
        internal const uint DBT_CONFIGCHANGED = 0x0018;
        //Other constant definitions
        internal const uint DBT_DEVTYP_DEVICEINTERFACE = 0x05;
        internal const uint DEVICE_NOTIFY_WINDOW_HANDLE = 0x00;
        internal const uint ERROR_SUCCESS = 0x00;
        internal const uint ERROR_NO_MORE_ITEMS = 0x00000103;
        internal const uint SPDRP_HARDWAREID = 0x00000001;

        //Various structure definitions for structures that this code will be using
        internal struct SP_DEVICE_INTERFACE_DATA
        {
            internal uint cbSize;               //DWORD
            internal Guid InterfaceClassGuid;   //GUID
            internal uint Flags;                //DWORD
            internal uint Reserved;             //ULONG_PTR MSDN says ULONG_PTR is "typedef unsigned __int3264 ULONG_PTR;"  
        }

        internal struct SP_DEVICE_INTERFACE_DETAIL_DATA
        {
            internal uint cbSize;               //DWORD
            internal char[] DevicePath;         //TCHAR array of any size
        }
        
        internal struct SP_DEVINFO_DATA
        {
            internal uint cbSize;       //DWORD
            internal Guid ClassGuid;    //GUID
            internal uint DevInst;      //DWORD
            internal uint Reserved;     //ULONG_PTR  MSDN says ULONG_PTR is "typedef unsigned __int3264 ULONG_PTR;"  
        }

        internal struct DEV_BROADCAST_DEVICEINTERFACE
        {
            internal uint dbcc_size;            //DWORD
            internal uint dbcc_devicetype;      //DWORD
            internal uint dbcc_reserved;        //DWORD
            internal Guid dbcc_classguid;       //GUID
            internal char[] dbcc_name;          //TCHAR array
        }

        //DLL Imports.  Need these to access various C style unmanaged functions contained in their respective DLL files.
        //--------------------------------------------------------------------------------------------------------------
        //Returns a HDEVINFO type for a device information set.  We will need the 
        //HDEVINFO as in input parameter for calling many of the other SetupDixxx() functions.
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern IntPtr SetupDiGetClassDevs(
            ref Guid ClassGuid,     //LPGUID    Input: Need to supply the class GUID. 
            IntPtr Enumerator,      //PCTSTR    Input: Use NULL here, not important for our purposes
            IntPtr hwndParent,      //HWND      Input: Use NULL here, not important for our purposes
            uint Flags);            //DWORD     Input: Flags describing what kind of filtering to use.

	    //Gives us "PSP_DEVICE_INTERFACE_DATA" which contains the Interface specific GUID (different
	    //from class GUID).  We need the interface GUID to get the device path.
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool SetupDiEnumDeviceInterfaces(
            IntPtr DeviceInfoSet,           //Input: Give it the HDEVINFO we got from SetupDiGetClassDevs()
            IntPtr DeviceInfoData,          //Input (optional)
            ref Guid InterfaceClassGuid,    //Input 
            uint MemberIndex,               //Input: "Index" of the device you are interested in getting the path for.
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);    //Output: This function fills in an "SP_DEVICE_INTERFACE_DATA" structure.

        //SetupDiDestroyDeviceInfoList() frees up memory by destroying a DeviceInfoList
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool SetupDiDestroyDeviceInfoList(
            IntPtr DeviceInfoSet);          //Input: Give it a handle to a device info list to deallocate from RAM.

        //SetupDiEnumDeviceInfo() fills in an "SP_DEVINFO_DATA" structure, which we need for SetupDiGetDeviceRegistryProperty()
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool SetupDiEnumDeviceInfo(
            IntPtr DeviceInfoSet,
            uint MemberIndex,
            ref SP_DEVINFO_DATA DeviceInterfaceData);

        //SetupDiGetDeviceRegistryProperty() gives us the hardware ID, which we use to check to see if it has matching VID/PID
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool SetupDiGetDeviceRegistryProperty(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            uint Property,
            ref uint PropertyRegDataType,
            IntPtr PropertyBuffer,
            uint PropertyBufferSize,
            ref uint RequiredSize);

        //SetupDiGetDeviceInterfaceDetail() gives us a device path, which is needed before CreateFile() can be used.
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool SetupDiGetDeviceInterfaceDetail(
            IntPtr DeviceInfoSet,                   //Input: Wants HDEVINFO which can be obtained from SetupDiGetClassDevs()
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData,                    //Input: Pointer to an structure which defines the device interface.  
            IntPtr  DeviceInterfaceDetailData,      //Output: Pointer to a SP_DEVICE_INTERFACE_DETAIL_DATA structure, which will receive the device path.
            uint DeviceInterfaceDetailDataSize,     //Input: Number of bytes to retrieve.
            ref uint RequiredSize,                  //Output (optional): The number of bytes needed to hold the entire struct 
            IntPtr DeviceInfoData);                 //Output (optional): Pointer to a SP_DEVINFO_DATA structure

        //Overload for SetupDiGetDeviceInterfaceDetail().  Need this one since we can't pass NULL pointers directly in C#.
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool SetupDiGetDeviceInterfaceDetail(
            IntPtr DeviceInfoSet,                   //Input: Wants HDEVINFO which can be obtained from SetupDiGetClassDevs()
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData,               //Input: Pointer to an structure which defines the device interface.  
            IntPtr DeviceInterfaceDetailData,       //Output: Pointer to a SP_DEVICE_INTERFACE_DETAIL_DATA structure, which will contain the device path.
            uint DeviceInterfaceDetailDataSize,     //Input: Number of bytes to retrieve.
            IntPtr RequiredSize,                    //Output (optional): Pointer to a DWORD to tell you the number of bytes needed to hold the entire struct 
            IntPtr DeviceInfoData);                 //Output (optional): Pointer to a SP_DEVINFO_DATA structure

        //Need this function for receiving all of the WM_DEVICECHANGE messages.  See MSDN documentation for
        //description of what this function does/how to use it. Note: name is remapped "RegisterDeviceNotificationUM" to
        //avoid possible build error conflicts.
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern IntPtr RegisterDeviceNotification(
            IntPtr hRecipient,
            IntPtr NotificationFilter,
            uint Flags);

        //Takes in a device path and opens a handle to the device.
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode, 
            IntPtr lpSecurityAttributes, 
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes, 
            IntPtr hTemplateFile);

        //Uses a handle (created with CreateFile()), and lets us write USB data to the device.
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool WriteFile(
            SafeFileHandle hFile,
            byte[] lpBuffer,
            uint nNumberOfBytesToWrite,
            ref uint lpNumberOfBytesWritten,
            IntPtr lpOverlapped);

        //Uses a handle (created with CreateFile()), and lets us read USB data from the device.
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool ReadFile(
            SafeFileHandle hFile,
            IntPtr lpBuffer,
            uint nNumberOfBytesToRead,
            ref uint lpNumberOfBytesRead,
            IntPtr lpOverlapped);



	    //--------------- Global Varibles Section ------------------
	    //USB related variables that need to have wide scope.
	    bool AttachedState = false;						//Need to keep track of the USB device attachment status for proper plug and play operation.
	    bool AttachedButBroken = false;
        SafeFileHandle WriteHandleToUSBDevice = null;
        SafeFileHandle ReadHandleToUSBDevice = null;
        String DevicePath = null;   //Need the find the proper device path before you can open file handles.
        
	    //Variables used by the application/form updates.
        byte eeprom_data_sw = 0;
        byte[,] eeprom_data = new byte[Constants.OUTPUT_NUM, Constants.EEPROM_DATA_SIZE];
        bool[] ChangeAssign = new bool[Constants.OUTPUT_NUM] { true, true, true, true, true, true };
        bool ConnectFirstTime = true;
        bool NoConnectFirstTime = true;
        bool Reset_btn_pressed = false;

        bool ReadFromDevice = true;
        bool ReadFromDeviceComp = false;

        bool VersionReadReq = true;
        bool VersionReadComp = false;
        byte[] version_buff = new byte[64];

        string[] sw_pattern_name = new string[Constants.INPUT_TYPE_NUM] { "設定なし", "ONのとき点灯", "OFFのとき点灯", "ONの度にON/OFF反転", "OFFの度にON/OFF反転" };
        byte[] sw_pattern_value = new byte[Constants.INPUT_TYPE_NUM] { 0, 1, 2, 3, 4 };
        string[] light_pattern_name = new string[Constants.OUTPUT_TYPE_NUM] { "未設定", "ON", "点滅", "明減", "ゆらぎ", "蛍光灯", "マズルフラッシュ", "回転灯" };
        byte[] light_pattern_value = new byte[Constants.OUTPUT_TYPE_NUM] { 0, 1, 2, 3, 4, 5, 6, 7 };

        bool sw_setting_pressed = false;
        byte sw_setting_rewrite_val = 0;
        bool output_setting_pressed = false;
        byte output_setting_select_no = 0;
        byte[] output_setting_rewrite_val = new byte[Constants.EEPROM_DATA_SIZE];
        bool output_setting_rotationg_light_rewrite_flag = false;
        byte output_led_on_checkbox = 0xFF;
        byte output_led_on_checkbox_rewrite_val = 0;

        // import
        bool import_setting_pressed = false;
        byte import_eeprom_data_sw = 0;
        byte[,] import_eeprom_data = new byte[Constants.OUTPUT_NUM, Constants.EEPROM_DATA_SIZE];
        // 設定ファイルヘッダ
        // ヘッダ "全サイズ","ファイルバージョン","ヘッダサイズ","モデル名サイズ","入力設定サイズ","入力数","出力設定サイズ","出力数",
        // 全サイズ = ヘッダサイズ + 製品型番サイズ + 入力設定サイズ*入力数 + 出力設定サイズ*出力数
        byte[] setting_file_header = new byte[Constants.SETTING_FILE_HEADER_SIZE] { 0x57, 0x01, 0x10, 0x10, 0x01, 0x01, 0x09, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
        // 製品型番 MMLED
        byte[] setting_file_model_name = new byte[Constants.SETTING_FILE_MODEL_NAME_SIZE] { 0x4D, 0x4D, 0x4C, 0x45, 0x44, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, };

        bool setup_default_set = false;
        byte[] default_val = new byte[Constants.OUTPUT_NUM * Constants.EEPROM_DATA_SIZE]
                                        {0x01, 0x00, 0x00, 0x14, 0x00, 0x00, 0x00, 0x00, 0x00,
                                        0x02, 0x00, 0x00, 0x14, 0xE8, 0x03, 0xE8, 0x03, 0x00,
                                        0x03, 0x00, 0x00, 0x14, 0xE8, 0x03, 0xE8, 0x03, 0x00,
                                        0x04, 0x00, 0x00, 0x03, 0x05, 0x00, 0x00, 0x00, 0x00,
                                        0x05, 0x00, 0x00, 0x14, 0x03, 0x00, 0x00, 0x00, 0x00,
                                        0x06, 0x00, 0x00, 0x14, 0x03, 0x64, 0x00, 0xF4, 0x01};


        //Globally Unique Identifier (GUID) for HID class devices.  Windows uses GUIDs to identify things.
        Guid InterfaceClassGuid = new Guid(0x4d1e55b2, 0xf16f, 0x11cf, 0x88, 0xcb, 0x00, 0x11, 0x11, 0x00, 0x00, 0x30); 
	    //--------------- End of Global Varibles ------------------

        //-------------------------------------------------------END CUT AND PASTE BLOCK-------------------------------------------------------------------------------------
        //-------------------------------------------------------------------------------------------------------------------------------------------------------------------


        //Need to check "Allow unsafe code" checkbox in build properties to use unsafe keyword.  Unsafe is needed to
        //properly interact with the unmanged C++ style APIs used to find and connect with the USB device.
        public unsafe Form1()
        {
            InitializeComponent();

            // フォームの表示サイズ（デザイナー上の大きさより下側を切って表示する）
            // 中身の大きさ（ClientSize）で指定する。元はウィンドウ全体の大きさ Size = 1080x370 で指定していたが、
            // .NET 4.5 以降向けにビルドすると exe のサブシステムバージョンが 6.00 になって窓枠が太くなり、
            // 中身が下と右にはみ出した。1074x341 は公式版（.NET 4.0 向け）を Windows 11 で表示したときの中身の大きさ
            // デザイナーの MaximumSize（1080x538）も細い窓枠を前提にしたウィンドウ全体の大きさで、そのままだと幅が 1080 で
            // 頭打ちになる。いったん外してから中身の大きさを決め、その時のウィンドウの大きさを上限にする
            this.MaximumSize = System.Drawing.Size.Empty;
            this.ClientSize = new System.Drawing.Size(1074, 341);
            this.MaximumSize = this.Size;
            
            //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
            //-------------------------------------------------------BEGIN CUT AND PASTE BLOCK-----------------------------------------------------------------------------------
            //Additional constructor code
            //自分自身のバージョン情報を取得する
            System.Diagnostics.FileVersionInfo fver = System.Diagnostics.FileVersionInfo.GetVersionInfo(System.Reflection.Assembly.GetExecutingAssembly().Location);
            this.Text += fver.FileMajorPart.ToString() + "." + fver.FileMinorPart.ToString() + "." + fver.FileBuildPart.ToString();

            // 入力初期設定
            for (int fi = 0; fi < sw_pattern_name.Length; fi++ )
            {
                cmbbx_sw_pattern.Items.Add(sw_pattern_name[fi]);
            }
            cmbbx_sw_pattern.SelectedIndex = 0;

            // 出力初期設定
            for (int fi = 0; fi < Constants.OUTPUT_NUM; fi++ )
            {
                cmbbx_output_no.Items.Add(string.Format("出力{0}", fi + 1));
            }
            cmbbx_output_no.SelectedIndex = 0;
            for (int fi = 0; fi < light_pattern_name.Length; fi++)
            {
                cmbbx_output_pattern.Items.Add(light_pattern_name[fi]);
            }
            cmbbx_output_pattern.SelectedIndex = 0;

            // 設定 リスト表示
            string[] item1 = { "ID", "ID", "", "" };
            for (int fi = 0; fi < Constants.OUTPUT_NUM; fi++)
            {
                item1[0] = string.Format("{0}", fi + 1);
                item1[1] = string.Format("{0}", fi + 1);
                listView1.Items.Add(new ListViewItem(item1));
            }


            //Register for WM_DEVICECHANGE notifications.  This code uses these messages to detect plug and play connection/disconnection events for USB devices
            DEV_BROADCAST_DEVICEINTERFACE DeviceBroadcastHeader = new DEV_BROADCAST_DEVICEINTERFACE();
            DeviceBroadcastHeader.dbcc_devicetype = DBT_DEVTYP_DEVICEINTERFACE;
            DeviceBroadcastHeader.dbcc_size = (uint)Marshal.SizeOf(DeviceBroadcastHeader);
            DeviceBroadcastHeader.dbcc_reserved = 0;	//Reserved says not to use...
            DeviceBroadcastHeader.dbcc_classguid = InterfaceClassGuid;

            //Need to get the address of the DeviceBroadcastHeader to call RegisterDeviceNotification(), but
            //can't use "&DeviceBroadcastHeader".  Instead, using a roundabout means to get the address by 
            //making a duplicate copy using Marshal.StructureToPtr().
            IntPtr pDeviceBroadcastHeader = IntPtr.Zero;  //Make a pointer.
            pDeviceBroadcastHeader = Marshal.AllocHGlobal(Marshal.SizeOf(DeviceBroadcastHeader)); //allocate memory for a new DEV_BROADCAST_DEVICEINTERFACE structure, and return the address 
            Marshal.StructureToPtr(DeviceBroadcastHeader, pDeviceBroadcastHeader, false);  //Copies the DeviceBroadcastHeader structure into the memory already allocated at DeviceBroadcastHeaderWithPointer
            RegisterDeviceNotification(this.Handle, pDeviceBroadcastHeader, DEVICE_NOTIFY_WINDOW_HANDLE);
 

			//Now make an initial attempt to find the USB device, if it was already connected to the PC and enumerated prior to launching the application.
			//If it is connected and present, we should open read and write handles to the device so we can communicate with it later.
			//If it was not connected, we will have to wait until the user plugs the device in, and the WM_DEVICECHANGE callback function can process
			//the message and again search for the device.
			if(CheckIfPresentAndGetUSBDevicePath())	//Check and make sure at least one device with matching VID/PID is attached
			{
				uint ErrorStatusWrite;
				uint ErrorStatusRead;


				//We now have the proper device path, and we can finally open read and write handles to the device.
                WriteHandleToUSBDevice = CreateFile(DevicePath, GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                ErrorStatusWrite = (uint)Marshal.GetLastWin32Error();
                ReadHandleToUSBDevice = CreateFile(DevicePath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                ErrorStatusRead = (uint)Marshal.GetLastWin32Error();

				if((ErrorStatusWrite == ERROR_SUCCESS) && (ErrorStatusRead == ERROR_SUCCESS))
				{
					AttachedState = true;		//Let the rest of the PC application know the USB device is connected, and it is safe to read/write to it
					AttachedButBroken = false;
                    StatusBox_lbl.Text = "デバイス検出済";
				}
				else //for some reason the device was physically plugged in, but one or both of the read/write handles didn't open successfully...
				{
					AttachedState = false;		//Let the rest of this application known not to read/write to the device.
					AttachedButBroken = true;	//Flag so that next time a WM_DEVICECHANGE message occurs, can retry to re-open read/write pipes
					if(ErrorStatusWrite == ERROR_SUCCESS)
						WriteHandleToUSBDevice.Close();
					if(ErrorStatusRead == ERROR_SUCCESS)
						ReadHandleToUSBDevice.Close();
				}
			}
			else	//Device must not be connected (or not programmed with correct firmware)
			{
				AttachedState = false;
				AttachedButBroken = false;
			}

            if (AttachedState == true)
            {
                StatusBox_lbl.Text = "デバイス検出済";
            }
            else
            {
                StatusBox_lbl.Text = "デバイス未検出";
            }

			ReadWriteThread.RunWorkerAsync();	//Recommend performing USB read/write operations in a separate thread.  Otherwise,
												//the Read/Write operations are effectively blocking functions and can lock up the
												//user interface if the I/O operations take a long time to complete.

            //-------------------------------------------------------END CUT AND PASTE BLOCK-------------------------------------------------------------------------------------
            //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
        }


        //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
        //-------------------------------------------------------BEGIN CUT AND PASTE BLOCK-----------------------------------------------------------------------------------

        //FUNCTION:	CheckIfPresentAndGetUSBDevicePath()
        //PURPOSE:	Check if a USB device is currently plugged in with a matching VID and PID
        //INPUT:	Uses globally declared String DevicePath, globally declared GUID, and the MY_DEVICE_ID constant.
        //OUTPUT:	Returns BOOL.  TRUE when device with matching VID/PID found.  FALSE if device with VID/PID could not be found.
        //			When returns TRUE, the globally accessable "DetailedInterfaceDataStructure" will contain the device path
        //			to the USB device with the matching VID/PID.

        bool CheckIfPresentAndGetUSBDevicePath()
        {
		    /* 
		    Before we can "connect" our application to our USB embedded device, we must first find the device.
		    A USB bus can have many devices simultaneously connected, so somehow we have to find our device only.
		    This is done with the Vendor ID (VID) and Product ID (PID).  Each USB product line should have
		    a unique combination of VID and PID.  

		    Microsoft has created a number of functions which are useful for finding plug and play devices.  Documentation
		    for each function used can be found in the MSDN library.  We will be using the following functions (unmanaged C functions):

		    SetupDiGetClassDevs()					//provided by setupapi.dll, which comes with Windows
		    SetupDiEnumDeviceInterfaces()			//provided by setupapi.dll, which comes with Windows
		    GetLastError()							//provided by kernel32.dll, which comes with Windows
		    SetupDiDestroyDeviceInfoList()			//provided by setupapi.dll, which comes with Windows
		    SetupDiGetDeviceInterfaceDetail()		//provided by setupapi.dll, which comes with Windows
		    SetupDiGetDeviceRegistryProperty()		//provided by setupapi.dll, which comes with Windows
		    CreateFile()							//provided by kernel32.dll, which comes with Windows

            In order to call these unmanaged functions, the Marshal class is very useful.
             
		    We will also be using the following unusual data types and structures.  Documentation can also be found in
		    the MSDN library:

		    PSP_DEVICE_INTERFACE_DATA
		    PSP_DEVICE_INTERFACE_DETAIL_DATA
		    SP_DEVINFO_DATA
		    HDEVINFO
		    HANDLE
		    GUID

		    The ultimate objective of the following code is to get the device path, which will be used elsewhere for getting
		    read and write handles to the USB device.  Once the read/write handles are opened, only then can this
		    PC application begin reading/writing to the USB device using the WriteFile() and ReadFile() functions.

		    Getting the device path is a multi-step round about process, which requires calling several of the
		    SetupDixxx() functions provided by setupapi.dll.
		    */

            try
            {
		        IntPtr DeviceInfoTable = IntPtr.Zero;
		        SP_DEVICE_INTERFACE_DATA InterfaceDataStructure = new SP_DEVICE_INTERFACE_DATA();
                SP_DEVICE_INTERFACE_DETAIL_DATA DetailedInterfaceDataStructure = new SP_DEVICE_INTERFACE_DETAIL_DATA();
                SP_DEVINFO_DATA DevInfoData = new SP_DEVINFO_DATA();

		        uint InterfaceIndex = 0;
		        uint dwRegType = 0;
		        uint dwRegSize = 0;
                uint dwRegSize2 = 0;
		        uint StructureSize = 0;
		        IntPtr PropertyValueBuffer = IntPtr.Zero;
		        bool MatchFound = false;
                bool MatchFound2 = false;
                uint ErrorStatus;
		        uint LoopCounter = 0;

                //Use the formatting: "Vid_xxxx&Pid_xxxx" where xxxx is a 16-bit hexadecimal number.
                //Make sure the value appearing in the parathesis matches the USB device descriptor
                //of the device that this aplication is intending to find.
                String DeviceIDToFind = "Vid_22ea&Pid_0088";


		        //First populate a list of plugged in devices (by specifying "DIGCF_PRESENT"), which are of the specified class GUID. 
		        DeviceInfoTable = SetupDiGetClassDevs(ref InterfaceClassGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);

                if(DeviceInfoTable != IntPtr.Zero)
                {
		            //Now look through the list we just populated.  We are trying to see if any of them match our device. 
		            while(true)
		            {
                        InterfaceDataStructure.cbSize = (uint)Marshal.SizeOf(InterfaceDataStructure);
			            if(SetupDiEnumDeviceInterfaces(DeviceInfoTable, IntPtr.Zero, ref InterfaceClassGuid, InterfaceIndex, ref InterfaceDataStructure))
			            {
                            ErrorStatus = (uint)Marshal.GetLastWin32Error();
                            if (ErrorStatus == ERROR_NO_MORE_ITEMS)	//Did we reach the end of the list of matching devices in the DeviceInfoTable?
				            {	//Cound not find the device.  Must not have been attached.
					            SetupDiDestroyDeviceInfoList(DeviceInfoTable);	//Clean up the old structure we no longer need.
					            return false;		
				            }
			            }
			            else	//Else some other kind of unknown error ocurred...
			            {
                            ErrorStatus = (uint)Marshal.GetLastWin32Error();
				            SetupDiDestroyDeviceInfoList(DeviceInfoTable);	//Clean up the old structure we no longer need.
				            return false;	
			            }

			            //Now retrieve the hardware ID from the registry.  The hardware ID contains the VID and PID, which we will then 
			            //check to see if it is the correct device or not.

			            //Initialize an appropriate SP_DEVINFO_DATA structure.  We need this structure for SetupDiGetDeviceRegistryProperty().
                        DevInfoData.cbSize = (uint)Marshal.SizeOf(DevInfoData);
			            SetupDiEnumDeviceInfo(DeviceInfoTable, InterfaceIndex, ref DevInfoData);

			            //First query for the size of the hardware ID, so we can know how big a buffer to allocate for the data.
			            SetupDiGetDeviceRegistryProperty(DeviceInfoTable, ref DevInfoData, SPDRP_HARDWAREID, ref dwRegType, IntPtr.Zero, 0, ref dwRegSize);

			            //Allocate a buffer for the hardware ID.
                        //Should normally work, but could throw exception "OutOfMemoryException" if not enough resources available.
                        PropertyValueBuffer = Marshal.AllocHGlobal((int)dwRegSize);

			            //Retrieve the hardware IDs for the current device we are looking at.  PropertyValueBuffer gets filled with a 
			            //REG_MULTI_SZ (array of null terminated strings).  To find a device, we only care about the very first string in the
			            //buffer, which will be the "device ID".  The device ID is a string which contains the VID and PID, in the example 
			            //format "Vid_04d8&Pid_003f".
                        SetupDiGetDeviceRegistryProperty(DeviceInfoTable, ref DevInfoData, SPDRP_HARDWAREID, ref dwRegType, PropertyValueBuffer, dwRegSize, ref dwRegSize2);

			            //Now check if the first string in the hardware ID matches the device ID of the USB device we are trying to find.
			            String DeviceIDFromRegistry = Marshal.PtrToStringUni(PropertyValueBuffer); //Make a new string, fill it with the contents from the PropertyValueBuffer

			            Marshal.FreeHGlobal(PropertyValueBuffer);		//No longer need the PropertyValueBuffer, free the memory to prevent potential memory leaks

			            //Convert both strings to lower case.  This makes the code more robust/portable accross OS Versions
			            DeviceIDFromRegistry = DeviceIDFromRegistry.ToLowerInvariant();	
			            DeviceIDToFind = DeviceIDToFind.ToLowerInvariant();
                        //Now check if the hardware ID we are looking at contains the correct VID/PID
			            MatchFound = DeviceIDFromRegistry.Contains(DeviceIDToFind);
                        MatchFound2 = true;
                        if (MatchFound == true && MatchFound2 == true)
			            {
                            //Device must have been found.  In order to open I/O file handle(s), we will need the actual device path first.
				            //We can get the path by calling SetupDiGetDeviceInterfaceDetail(), however, we have to call this function twice:  The first
				            //time to get the size of the required structure/buffer to hold the detailed interface data, then a second time to actually 
				            //get the structure (after we have allocated enough memory for the structure.)
                            DetailedInterfaceDataStructure.cbSize = (uint)Marshal.SizeOf(DetailedInterfaceDataStructure);
				            //First call populates "StructureSize" with the correct value
				            SetupDiGetDeviceInterfaceDetail(DeviceInfoTable, ref InterfaceDataStructure, IntPtr.Zero, 0, ref StructureSize, IntPtr.Zero);
                            //Need to call SetupDiGetDeviceInterfaceDetail() again, this time specifying a pointer to a SP_DEVICE_INTERFACE_DETAIL_DATA buffer with the correct size of RAM allocated.
                            //First need to allocate the unmanaged buffer and get a pointer to it.
                            IntPtr pUnmanagedDetailedInterfaceDataStructure = IntPtr.Zero;  //Declare a pointer.
                            pUnmanagedDetailedInterfaceDataStructure = Marshal.AllocHGlobal((int)StructureSize);    //Reserve some unmanaged memory for the structure.
                            DetailedInterfaceDataStructure.cbSize = 6; //Initialize the cbSize parameter (4 bytes for DWORD + 2 bytes for unicode null terminator)
                            Marshal.StructureToPtr(DetailedInterfaceDataStructure, pUnmanagedDetailedInterfaceDataStructure, false); //Copy managed structure contents into the unmanaged memory buffer.

                            //Now call SetupDiGetDeviceInterfaceDetail() a second time to receive the device path in the structure at pUnmanagedDetailedInterfaceDataStructure.
                            if (SetupDiGetDeviceInterfaceDetail(DeviceInfoTable, ref InterfaceDataStructure, pUnmanagedDetailedInterfaceDataStructure, StructureSize, IntPtr.Zero, IntPtr.Zero))
                            {
                                //Need to extract the path information from the unmanaged "structure".  The path starts at (pUnmanagedDetailedInterfaceDataStructure + sizeof(DWORD)).
                                IntPtr pToDevicePath = new IntPtr((uint)pUnmanagedDetailedInterfaceDataStructure.ToInt32() + 4);  //Add 4 to the pointer (to get the pointer to point to the path, instead of the DWORD cbSize parameter)
                                DevicePath = Marshal.PtrToStringUni(pToDevicePath); //Now copy the path information into the globally defined DevicePath String.
                                
                                //We now have the proper device path, and we can finally use the path to open I/O handle(s) to the device.
                                SetupDiDestroyDeviceInfoList(DeviceInfoTable);	//Clean up the old structure we no longer need.
                                Marshal.FreeHGlobal(pUnmanagedDetailedInterfaceDataStructure);  //No longer need this unmanaged SP_DEVICE_INTERFACE_DETAIL_DATA buffer.  We already extracted the path information.
                                return true;    //Returning the device path in the global DevicePath String
                            }
                            else //Some unknown failure occurred
                            {
                                uint ErrorCode = (uint)Marshal.GetLastWin32Error();
                                SetupDiDestroyDeviceInfoList(DeviceInfoTable);	//Clean up the old structure.
                                Marshal.FreeHGlobal(pUnmanagedDetailedInterfaceDataStructure);  //No longer need this unmanaged SP_DEVICE_INTERFACE_DETAIL_DATA buffer.  We already extracted the path information.
                                return false;    
                            }
                        }

			            InterfaceIndex++;	
			            //Keep looping until we either find a device with matching VID and PID, or until we run out of devices to check.
			            //However, just in case some unexpected error occurs, keep track of the number of loops executed.
			            //If the number of loops exceeds a very large number, exit anyway, to prevent inadvertent infinite looping.
			            LoopCounter++;
			            if(LoopCounter == 10000000)	//Surely there aren't more than 10 million devices attached to any forseeable PC...
			            {
				            return false;
			            }
		            }//end of while(true)
                }
                return false;
            }//end of try
            catch
            {
                //Something went wrong if PC gets here.  Maybe a Marshal.AllocHGlobal() failed due to insufficient resources or something.
			    return false;	
            }
        }
        //-------------------------------------------------------END CUT AND PASTE BLOCK-------------------------------------------------------------------------------------
        //-------------------------------------------------------------------------------------------------------------------------------------------------------------------


        //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
        //-------------------------------------------------------BEGIN CUT AND PASTE BLOCK-----------------------------------------------------------------------------------
        //This is a callback function that gets called when a Windows message is received by the form.
        //We will receive various different types of messages, but the ones we really want to use are the WM_DEVICECHANGE messages.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DEVICECHANGE)
            {
                if (((int)m.WParam == DBT_DEVICEARRIVAL) || ((int)m.WParam == DBT_DEVICEREMOVEPENDING) || ((int)m.WParam == DBT_DEVICEREMOVECOMPLETE) || ((int)m.WParam == DBT_CONFIGCHANGED))
                {
                    //WM_DEVICECHANGE messages by themselves are quite generic, and can be caused by a number of different
                    //sources, not just your USB hardware device.  Therefore, must check to find out if any changes relavant
                    //to your device (with known VID/PID) took place before doing any kind of opening or closing of handles/endpoints.
                    //(the message could have been totally unrelated to your application/USB device)

                    if (CheckIfPresentAndGetUSBDevicePath())	//Check and make sure at least one device with matching VID/PID is attached
                    {
                        //If executes to here, this means the device is currently attached and was found.
                        //This code needs to decide however what to do, based on whether or not the device was previously known to be
                        //attached or not.
                        if ((AttachedState == false) || (AttachedButBroken == true))	//Check the previous attachment state
                        {
                            uint ErrorStatusWrite;
                            uint ErrorStatusRead;

                            //We obtained the proper device path (from CheckIfPresentAndGetUSBDevicePath() function call), and it
                            //is now possible to open read and write handles to the device.
                            WriteHandleToUSBDevice = CreateFile(DevicePath, GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                            ErrorStatusWrite = (uint)Marshal.GetLastWin32Error();
                            ReadHandleToUSBDevice = CreateFile(DevicePath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                            ErrorStatusRead = (uint)Marshal.GetLastWin32Error();

                            if ((ErrorStatusWrite == ERROR_SUCCESS) && (ErrorStatusRead == ERROR_SUCCESS))
                            {
                                AttachedState = true;		//Let the rest of the PC application know the USB device is connected, and it is safe to read/write to it
                                AttachedButBroken = false;
                                StatusBox_lbl.Text = "デバイス検出済";
                            }
                            else //for some reason the device was physically plugged in, but one or both of the read/write handles didn't open successfully...
                            {
                                AttachedState = false;		//Let the rest of this application known not to read/write to the device.
                                AttachedButBroken = true;	//Flag so that next time a WM_DEVICECHANGE message occurs, can retry to re-open read/write pipes
                                if (ErrorStatusWrite == ERROR_SUCCESS)
                                    WriteHandleToUSBDevice.Close();
                                if (ErrorStatusRead == ERROR_SUCCESS)
                                    ReadHandleToUSBDevice.Close();
                            }
                        }
                        //else we did find the device, but AttachedState was already true.  In this case, don't do anything to the read/write handles,
                        //since the WM_DEVICECHANGE message presumably wasn't caused by our USB device.  
                    }
                    else	//Device must not be connected (or not programmed with correct firmware)
                    {
                        if (AttachedState == true)		//If it is currently set to true, that means the device was just now disconnected
                        {
                            AttachedState = false;
                            WriteHandleToUSBDevice.Close();
                            ReadHandleToUSBDevice.Close();
                        }
                        AttachedState = false;
                        AttachedButBroken = false;
                    }
                }
            } //end of: if(m.Msg == WM_DEVICECHANGE)

            base.WndProc(ref m);
        } //end of: WndProc() function
        //-------------------------------------------------------END CUT AND PASTE BLOCK-------------------------------------------------------------------------------------
        //-------------------------------------------------------------------------------------------------------------------------------------------------------------------


        private void ReadWriteThread_DoWork(object sender, DoWorkEventArgs e)
        {
            //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
            //-------------------------------------------------------BEGIN CUT AND PASTE BLOCK-----------------------------------------------------------------------------------

            /*This thread does the actual USB read/write operations (but only when AttachedState == true) to the USB device.
            It is generally preferrable to write applications so that read and write operations are handled in a separate
            thread from the main form.  This makes it so that the main form can remain responsive, even if the I/O operations
            take a very long time to complete.

            Since this is a separate thread, this code below executes independently from the rest of the
            code in this application.  All this thread does is read and write to the USB device.  It does not update
            the form directly with the new information it obtains (such as the ANxx/POT Voltage or pushbutton state).
            The information that this thread obtains is stored in atomic global variables.
            Form updates are handled by the FormUpdateTimer Tick event handler function.

            This application sends packets to the endpoint buffer on the USB device by using the "WriteFile()" function.
            This application receives packets from the endpoint buffer on the USB device by using the "ReadFile()" function.
            Both of these functions are documented in the MSDN library.  Calling ReadFile() is a not perfectly straight
            foward in C# environment, since one of the input parameters is a pointer to a buffer that gets filled by ReadFile().
            The ReadFile() function is therefore called through a wrapper function ReadFileManagedBuffer().

            All ReadFile() and WriteFile() operations in this example project are synchronous.  They are blocking function
            calls and only return when they are complete, or if they fail because of some event, such as the user unplugging
            the device.  It is possible to call these functions with "overlapped" structures, and use them as non-blocking
            asynchronous I/O function calls.  

            Note:  This code may perform differently on some machines when the USB device is plugged into the host through a
            USB 2.0 hub, as opposed to a direct connection to a root port on the PC.  In some cases the data rate may be slower
            when the device is connected through a USB 2.0 hub.  This performance difference is believed to be caused by
            the issue described in Microsoft knowledge base article 940021:
            http://support.microsoft.com/kb/940021/en-us 

            Higher effective bandwidth (up to the maximum offered by interrupt endpoints), both when connected
            directly and through a USB 2.0 hub, can generally be achieved by queuing up multiple pending read and/or
            write requests simultaneously.  This can be done when using	asynchronous I/O operations (calling ReadFile() and
            WriteFile()	with overlapped structures).  The Microchip	HID USB Bootloader application uses asynchronous I/O
            for some USB operations and the source code can be used	as an example.*/


            Byte[] OUTBuffer = new byte[65];	//Allocate a memory buffer equal to the OUT endpoint size + 1
		    Byte[] INBuffer = new byte[65];		//Allocate a memory buffer equal to the IN endpoint size + 1
		    uint BytesWritten = 0;
		    uint BytesRead = 0;

		    while(true)
		    {
                try
                {
                    if (AttachedState == true)	//Do not try to use the read/write handles unless the USB device is attached and ready
                    {
                        //Get ANxx/POT Voltage value from the microcontroller firmware.  Note: some demo boards may not have a pot
                        //on them.  In this case, the firmware may be configured to read an ANxx I/O pin voltage with the ADC
                        //instead.  If this is the case, apply a proper voltage to the pin.  See the firmware for exact implementation.

                        // ファームウェアバージョン読み込み
                        if (VersionReadReq == true)
                        {
                            VersionReadReq = false;

                            //Get the pushbutton state from the microcontroller firmware.
                            OUTBuffer[0] = 0;			//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                            OUTBuffer[1] = 0x56;		//0x56: ファームウェアのバージョンを取得

                            for (uint i = 2; i < 65; i++)	//This loop is not strictly necessary.  Simply initializes unused bytes to
                                OUTBuffer[i] = 0xFF;				//0xFF for lower EMI and power consumption when driving the USB cable.

                            //コマンドを送り、続けて応答を受け取る
                            if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                            {
                                //Now get the response packet from the firmware.
                                INBuffer[0] = 0;
                                {
                                    if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                                    {
                                        //INBuffer[0] is the report ID, which we don't care about.
                                        //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                        //INBuffer[2] contains the I/O port pin value for the pushbutton (see microcontroller firmware).  
                                        if (INBuffer[1] == 0x56)
                                        {
                                            for (uint i = 2; i < 65; i++)
                                            {
                                                version_buff[i - 2] = INBuffer[i];
                                            }
                                            VersionReadComp = true;
                                        }
                                    }
                                }
                            }
                            else
                            {
                                AttachedState = false;
                            }
                        }

                        if (ReadFromDevice == true)
                        {
                            ReadFromDevice = false;
                            OUTBuffer[0] = 0x00;	//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                            OUTBuffer[1] = 0x30;	//0x30: 設定値を取得（6 出力 × 9 バイト + 入力設定 + 点灯チェックボックス）
                            //Initialize the rest of the 64-byte packet to "0xFF".  Binary '1' bits do not use as much power, and do not cause as much EMI
                            //when they move across the USB cable.  USB traffic is "NRZI" encoded, where '1' bits do not cause the D+/D- signals to toggle states.
                            //This initialization is not strictly necessary however.
                            for (uint i = 2; i < 65; i++)
                                OUTBuffer[i] = 0xFF;

                            //コマンドを送り、続けて応答を受け取る
                            if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                            {
                                INBuffer[0] = 0;
                                //Now get the response packet from the firmware.
                                if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))		//Blocking function, unless an "overlapped" structure is used	
                                {
                                    //INBuffer[0] is the report ID, which we don't care about.
                                    //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                    if (INBuffer[1] == 0x30)
                                    {
                                        // 出力設定
                                        for (int fi = 0; fi < Constants.OUTPUT_NUM; fi++)
                                        {
                                            for (int fj = 0; fj < Constants.EEPROM_DATA_SIZE; fj++)
                                            {
                                                eeprom_data[fi,fj] = INBuffer[2 + (fi*Constants.EEPROM_DATA_SIZE) + fj];
                                            }
                                        }
                                        // 値チェック
                                        for (int fi = 0; fi < Constants.OUTPUT_NUM; fi++)
                                        {
                                            if (eeprom_data[fi, Constants.TYPE_INDEX] > Constants.OUTPUT_TYPE_MAX)
                                            {   //EEPROMの内容が壊れていないか、チェック
                                                eeprom_data[fi, Constants.TYPE_INDEX] = Constants.OUTPUT_TYPE_NONE;
                                                for (int fj = (Constants.TYPE_INDEX+1); fj < Constants.EEPROM_DATA_SIZE; fj++)
                                                {
                                                    eeprom_data[fi, fj] = 0;
                                                }
                                            }
                                        }
                                        // 入力設定
                                        eeprom_data_sw = INBuffer[2 + (Constants.OUTPUT_NUM * Constants.EEPROM_DATA_SIZE)];
                                        if (eeprom_data_sw > Constants.INPUT_TYPE_MAX)
                                        {   //EEPROMの内容が壊れていないか、チェック
                                            eeprom_data_sw = Constants.INPUT_TYPE_NONE;
                                        }
                                        // LED点灯チェックボックスステータス
                                        output_led_on_checkbox = INBuffer[2 + (Constants.OUTPUT_NUM * Constants.EEPROM_DATA_SIZE) + 1];

                                        ReadFromDeviceComp = true;
                                    }
                                }
                            }
                        }

                        // SW設定書き換え
                        if (sw_setting_pressed == true)
                        {
                            sw_setting_pressed = false;

                            for (uint i = 2; i < 65; i++)
                                OUTBuffer[i] = 0xFF;

                            OUTBuffer[0] = 0x00;	//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                            OUTBuffer[1] = 0x31;	//0x31: 入力（スイッチ）設定を書き込む（合言葉 55 AA FF AA 55 付き）
                            // 書き換えコードを追加
                            OUTBuffer[2] = 0x55;
                            OUTBuffer[3] = 0xAA;
                            OUTBuffer[4] = 0xFF;
                            OUTBuffer[5] = 0xAA;
                            OUTBuffer[6] = 0x55;

                            OUTBuffer[7] = sw_setting_rewrite_val;

                            //コマンドを送り、続けて応答を受け取る
                            if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                            {
                                INBuffer[0] = 0;
                                //Now get the response packet from the firmware.
                                if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))		//Blocking function, unless an "overlapped" structure is used	
                                {
                                    //INBuffer[0] is the report ID, which we don't care about.
                                    //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                    if (INBuffer[1] == 0x31)
                                    {
                                        ReadFromDevice = true;
                                        ReadFromDeviceComp = false;
                                    }
                                }
                            }
                        }
                        // 出力設定書き換え
                        if (output_setting_pressed == true)
                        {
                            output_setting_pressed = false;

                            for (uint i = 2; i < 65; i++)
                                OUTBuffer[i] = 0xFF;


                            if (output_setting_rotationg_light_rewrite_flag == true)
                            {   // 回転灯の書き換え
                                output_setting_rotationg_light_rewrite_flag = false;

                                int rotationg_rewrite_idx = 0;
                                if (output_setting_select_no < Constants.OUTPUT_TYPE_ROTATIONG_LIGHT_NUM)
                                {
                                    rotationg_rewrite_idx = 0;
                                }
                                else
                                {
                                    rotationg_rewrite_idx = Constants.OUTPUT_TYPE_ROTATIONG_LIGHT_NUM;
                                }

                                for (int rotationg_rewrite_count = 0; rotationg_rewrite_count < 3; rotationg_rewrite_count++)
                                {

                                    OUTBuffer[0] = 0x00;	//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                                    OUTBuffer[1] = 0x32;	//0x32: 出力設定（1 出力分）を書き込む（合言葉 55 AA FF AA 55 付き）
                                    // 書き換えコードを追加
                                    OUTBuffer[2] = 0x55;
                                    OUTBuffer[3] = 0xAA;
                                    OUTBuffer[4] = 0xFF;
                                    OUTBuffer[5] = 0xAA;
                                    OUTBuffer[6] = 0x55;

                                    OUTBuffer[7] = (byte)((rotationg_rewrite_idx + rotationg_rewrite_count) & 0xFF);
                                    for (int fi = 0; fi < Constants.EEPROM_DATA_SIZE; fi++)
                                    {
                                        OUTBuffer[8 + fi] = output_setting_rewrite_val[fi];
                                    }
                                    OUTBuffer[8 + Constants.EEPROM_DATA_SIZE] = output_led_on_checkbox_rewrite_val;

                                    //コマンドを送り、続けて応答を受け取る
                                    if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                                    {
                                        INBuffer[0] = 0;
                                        //Now get the response packet from the firmware.
                                        if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))		//Blocking function, unless an "overlapped" structure is used	
                                        {
                                            //INBuffer[0] is the report ID, which we don't care about.
                                            //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                            if (INBuffer[1] == 0x32)
                                            {
                                                ReadFromDevice = true;
                                                ReadFromDeviceComp = false;
                                            }
                                        }
                                    }
                                }
                            }
                            else
                            {   // 回転灯以外の書き換え

                                OUTBuffer[0] = 0x00;	//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                                OUTBuffer[1] = 0x32;	//0x32: 出力設定（1 出力分）を書き込む（合言葉 55 AA FF AA 55 付き）
                                // 書き換えコードを追加
                                OUTBuffer[2] = 0x55;
                                OUTBuffer[3] = 0xAA;
                                OUTBuffer[4] = 0xFF;
                                OUTBuffer[5] = 0xAA;
                                OUTBuffer[6] = 0x55;

                                OUTBuffer[7] = output_setting_select_no;
                                for (int fi = 0; fi < Constants.EEPROM_DATA_SIZE; fi++)
                                {
                                    OUTBuffer[8 + fi] = output_setting_rewrite_val[fi];
                                }
                                OUTBuffer[8 + Constants.EEPROM_DATA_SIZE] = output_led_on_checkbox_rewrite_val;

                                //コマンドを送り、続けて応答を受け取る
                                if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                                {
                                    INBuffer[0] = 0;
                                    //Now get the response packet from the firmware.
                                    if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))		//Blocking function, unless an "overlapped" structure is used	
                                    {
                                        //INBuffer[0] is the report ID, which we don't care about.
                                        //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                        if (INBuffer[1] == 0x32)
                                        {
                                            ReadFromDevice = true;
                                            ReadFromDeviceComp = false;
                                        }
                                    }
                                }
                            }
                        }
                        
                        if (Reset_btn_pressed == true)
                        {
                            for (uint i = 0; i < 65; i++)	//This loop is not strictly necessary.  Simply initializes unused bytes to
                                OUTBuffer[i] = 0xFF;		//0xFF for lower EMI and power consumption when driving the USB cable.

                            OUTBuffer[0] = 0x0;				//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                            OUTBuffer[1] = 0x55;		//0x55: ソフトリセット（ファーム書き換え時はこれでブートモードに入る）

                            WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero);	//Blocking function, unless an "overlapped" structure is used
                            Reset_btn_pressed = false;
                        }


                        // 設定ファイルインポート
                        if (import_setting_pressed == true)
                        {
                            import_setting_pressed = false;

                            for (uint i = 2; i < 65; i++)
                                OUTBuffer[i] = 0xFF;

                            OUTBuffer[0] = 0x00;	//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                            OUTBuffer[1] = 0x31;	//0x31: 入力（スイッチ）設定を書き込む（合言葉 55 AA FF AA 55 付き）
                            // 書き換えコードを追加
                            OUTBuffer[2] = 0x55;
                            OUTBuffer[3] = 0xAA;
                            OUTBuffer[4] = 0xFF;
                            OUTBuffer[5] = 0xAA;
                            OUTBuffer[6] = 0x55;

                            OUTBuffer[7] = import_eeprom_data_sw;

                            //コマンドを送り、続けて応答を受け取る
                            if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                            {
                                INBuffer[0] = 0;
                                //Now get the response packet from the firmware.
                                if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))		//Blocking function, unless an "overlapped" structure is used	
                                {
                                    //INBuffer[0] is the report ID, which we don't care about.
                                    //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                    if (INBuffer[1] == 0x31)
                                    {
                                        ReadFromDevice = true;
                                        ReadFromDeviceComp = false;
                                    }
                                }
                            }

                            for (byte output_idx = 0; output_idx < Constants.OUTPUT_NUM; output_idx++)
                            {
                                for (uint i = 2; i < 65; i++)
                                    OUTBuffer[i] = 0xFF;

                                OUTBuffer[0] = 0x00;	//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                                OUTBuffer[1] = 0x32;	//0x32: 出力設定（1 出力分）を書き込む（合言葉 55 AA FF AA 55 付き）
                                // 書き換えコードを追加
                                OUTBuffer[2] = 0x55;
                                OUTBuffer[3] = 0xAA;
                                OUTBuffer[4] = 0xFF;
                                OUTBuffer[5] = 0xAA;
                                OUTBuffer[6] = 0x55;

                                OUTBuffer[7] = output_idx;
                                for (int fi = 0; fi < Constants.EEPROM_DATA_SIZE; fi++)
                                {
                                    OUTBuffer[8 + fi] = import_eeprom_data[output_idx, fi];
                                }
                                OUTBuffer[8 + Constants.EEPROM_DATA_SIZE] = 0xFF;

                                //コマンドを送り、続けて応答を受け取る
                                if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                                {
                                    INBuffer[0] = 0;
                                    //Now get the response packet from the firmware.
                                    if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))		//Blocking function, unless an "overlapped" structure is used	
                                    {
                                        //INBuffer[0] is the report ID, which we don't care about.
                                        //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                        if (INBuffer[1] == 0x32)
                                        {
                                            ReadFromDevice = true;
                                            ReadFromDeviceComp = false;
                                        }
                                    }
                                }
                            }
                        }

                        // デフォルト値設定
                        if (setup_default_set == true)
                        {
                            setup_default_set = false;

                            for (uint i = 2; i < 65; i++)
                                OUTBuffer[i] = 0xFF;

                            OUTBuffer[0] = 0x00;	//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                            OUTBuffer[1] = 0x31;	//0x31: 入力（スイッチ）設定を書き込む（合言葉 55 AA FF AA 55 付き）
                            // 書き換えコードを追加
                            OUTBuffer[2] = 0x55;
                            OUTBuffer[3] = 0xAA;
                            OUTBuffer[4] = 0xFF;
                            OUTBuffer[5] = 0xAA;
                            OUTBuffer[6] = 0x55;

                            OUTBuffer[7] = Constants.INPUT_TYPE_NONE;

                            //コマンドを送り、続けて応答を受け取る
                            if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                            {
                                INBuffer[0] = 0;
                                //Now get the response packet from the firmware.
                                if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))		//Blocking function, unless an "overlapped" structure is used	
                                {
                                    //INBuffer[0] is the report ID, which we don't care about.
                                    //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                    if (INBuffer[1] == 0x31)
                                    {
                                        ReadFromDevice = true;
                                        ReadFromDeviceComp = false;
                                    }
                                }
                            }

                            for (byte output_idx = 0; output_idx < Constants.OUTPUT_NUM; output_idx++)
                            {
                                for (uint i = 2; i < 65; i++)
                                    OUTBuffer[i] = 0xFF;

                                OUTBuffer[0] = 0x00;	//The first byte is the "Report ID" and does not get sent over the USB bus.  Always set = 0.
                                OUTBuffer[1] = 0x32;	//0x32: 出力設定（1 出力分）を書き込む（合言葉 55 AA FF AA 55 付き）
                                // 書き換えコードを追加
                                OUTBuffer[2] = 0x55;
                                OUTBuffer[3] = 0xAA;
                                OUTBuffer[4] = 0xFF;
                                OUTBuffer[5] = 0xAA;
                                OUTBuffer[6] = 0x55;

                                OUTBuffer[7] = output_idx;
                                for (int fi = 0; fi < Constants.EEPROM_DATA_SIZE; fi++)
                                {
                                    OUTBuffer[8 + fi] = default_val[(output_idx * Constants.EEPROM_DATA_SIZE) + fi];
                                }
                                OUTBuffer[8 + Constants.EEPROM_DATA_SIZE] = 0xFF;

                                //コマンドを送り、続けて応答を受け取る
                                if (WriteFile(WriteHandleToUSBDevice, OUTBuffer, 65, ref BytesWritten, IntPtr.Zero))	//Blocking function, unless an "overlapped" structure is used
                                {
                                    INBuffer[0] = 0;
                                    //Now get the response packet from the firmware.
                                    if (ReadFileManagedBuffer(ReadHandleToUSBDevice, INBuffer, 65, ref BytesRead, IntPtr.Zero))		//Blocking function, unless an "overlapped" structure is used	
                                    {
                                        //INBuffer[0] is the report ID, which we don't care about.
                                        //INBuffer[1] is an echo back of the command (see microcontroller firmware).
                                        if (INBuffer[1] == 0x32)
                                        {
                                            ReadFromDevice = true;
                                            ReadFromDeviceComp = false;
                                        }
                                    }
                                }
                            }
                        }


                    } //end of: if(AttachedState == true)
                    else
                    {
                        Thread.Sleep(5);	//Add a small delay.  Otherwise, this while(true) loop can execute very fast and cause 
                                            //high CPU utilization, with no particular benefit to the application.
                    }
                }
                catch
                {
                    //Exceptions can occur during the read or write operations.  For example,
                    //exceptions may occur if for instance the USB device is physically unplugged
                    //from the host while the above read/write functions are executing.

                    //Don't need to do anything special in this case.  The application will automatically
                    //re-establish communications based on the global AttachedState boolean variable used
                    //in conjunction with the WM_DEVICECHANGE messages to dyanmically respond to Plug and Play
                    //USB connection events.
                }

		    } //end of while(true) loop
            //-------------------------------------------------------END CUT AND PASTE BLOCK-------------------------------------------------------------------------------------
            //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
        }



        private void FormUpdateTimer_Tick(object sender, EventArgs e)
        {
            //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
            //-------------------------------------------------------BEGIN CUT AND PASTE BLOCK-----------------------------------------------------------------------------------
            //This timer tick event handler function is used to update the user interface on the form, based on data
            //obtained asynchronously by the ReadWriteThread and the WM_DEVICECHANGE event handler functions.

            //Check if user interface on the form should be enabled or not, based on the attachment state of the USB device.
            if (AttachedState == true)
            {
                //Device is connected and ready to communicate, enable user interface on the form 
                StatusBox_lbl.Text = "デバイス検出済";

                if (ConnectFirstTime == true)
                {
                    ConnectFirstTime = false;
                    NoConnectFirstTime = true;

                    Status_C_pb.Visible = true;
                    Status_NC_pb.Visible = false;
                }
                if (ReadFromDeviceComp == true)
                {
                    ReadFromDeviceComp = false;

                    // コントロール有効
                    my_Display_Enabled(true);

                    //表示更新
                    my_Set_Display(output_setting_select_no);
                }

                if (VersionReadComp == true && version_buff[0] != 0x00)
                {
                    VersionReadComp = false;

                    // 読み込んだバージョンのメジャーバージョンを取り出す
                    string str_ver = Encoding.Default.GetString(version_buff);
                    // ファームウェアバージョン表示
                    lbl_FWVersion.Text = Constants.FIRMWARE_VERSION_STR + str_ver;
                }
            }
            if ((AttachedState == false) || (AttachedButBroken == true))
            {
                //Device not available to communicate. Disable user interface on the form.
                StatusBox_lbl.Text = "デバイス未検出";
                if (NoConnectFirstTime == true)
                {
                    NoConnectFirstTime = false;

                    Status_NC_pb.Visible = true;
                    Status_C_pb.Visible = false;

                    // バージョン読み込み要求
                    version_buff[0] = 0x00;
                    VersionReadComp = false;
                    VersionReadReq = true;

                    ReadFromDevice = true;
                    ReadFromDeviceComp = false;

                    // コントロール無効
                    my_Display_Enabled(false);
                    output_setting_select_no = 0;

                    setup_default_set = false;
                }
                // ファームウェアバージョン非表示
                lbl_FWVersion.Text = Constants.FIRMWARE_VERSION_STR;

                ConnectFirstTime = true;
            }


 
            //-------------------------------------------------------END CUT AND PASTE BLOCK-------------------------------------------------------------------------------------
            //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
        }


        //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
        //-------------------------------------------------------BEGIN CUT AND PASTE BLOCK-----------------------------------------------------------------------------------

        //--------------------------------------------------------------------------------------------------------------------------
        //FUNCTION:	ReadFileManagedBuffer()
        //PURPOSE:	Wrapper function to call ReadFile()
        //
        //INPUT:	Uses managed versions of the same input parameters as ReadFile() uses.
        //
        //OUTPUT:	Returns boolean indicating if the function call was successful or not.
        //          Also returns data in the byte[] INBuffer, and the number of bytes read. 
        //
        //Notes:    Wrapper function used to call the ReadFile() function.  ReadFile() takes a pointer to an unmanaged buffer and deposits
        //          the bytes read into the buffer.  However, can't pass a pointer to a managed buffer directly to ReadFile().
        //          This ReadFileManagedBuffer() is a wrapper function to make it so application code can call ReadFile() easier
        //          by specifying a managed buffer.
        //--------------------------------------------------------------------------------------------------------------------------
        public unsafe bool ReadFileManagedBuffer(SafeFileHandle hFile, byte[] INBuffer, uint nNumberOfBytesToRead, ref uint lpNumberOfBytesRead, IntPtr lpOverlapped)
        {
            IntPtr pINBuffer = IntPtr.Zero;

            try
            {
                pINBuffer = Marshal.AllocHGlobal((int)nNumberOfBytesToRead);    //Allocate some unmanged RAM for the receive data buffer.

                if (ReadFile(hFile, pINBuffer, nNumberOfBytesToRead, ref lpNumberOfBytesRead, lpOverlapped))
                {
                    Marshal.Copy(pINBuffer, INBuffer, 0, (int)lpNumberOfBytesRead);    //Copy over the data from unmanged memory into the managed byte[] INBuffer
                    Marshal.FreeHGlobal(pINBuffer);
                    return true;
                }
                else
                {
                    Marshal.FreeHGlobal(pINBuffer);
                    return false;
                }

            }
            catch
            {
                if (pINBuffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(pINBuffer);
                }
                return false;
            }
        }
        
        /// <summary>
        /// 表示コントロールの有効/無効設定
        /// </summary>
        /// <param name="flag"></param>
        private void my_Display_Enabled(bool flag)
        {
            try
            {
                // SW入力 設定
                gbx_input.Enabled = flag;

                // 出力 設定
                gbx_output.Enabled = flag;

                // soft reset
                btn_soft_reset.Enabled = flag;

                // 設定入出力
                btn_setup_export.Enabled = flag;
                btn_setup_import.Enabled = flag;

                btn_setup_init.Enabled = flag;

                if (flag == true)
                {
                }
                else
                {
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// 表示の更新をする
        /// </summary>
        /// <param name="display_type">更新対象画面</param>
        /// <param name="p_mouse_mode"></param>
        /// <param name="p_mouse_setting_data"></param>
        /// <param name="p_p_script_info"></param>
        /// <param name="p_script_info_datas"></param>
        private void my_Set_Display(byte p_output_select_no)
        {
            try
            {
                my_input_setting_disp(true);
                my_output_setting_disp(true, p_output_select_no);
                my_output_setting_list_disp(true);
            }
            catch
            {
            }
        }

        private void my_input_setting_disp(bool p_visibled)
        {
            try
            {
                if (eeprom_data_sw <= Constants.INPUT_TYPE_MAX)
                {
                    cmbbx_sw_pattern.SelectedIndex = eeprom_data_sw;
                }
            }
            catch
            {
            }
        }

        private void my_output_setting_disp(bool p_visibled, byte p_output_select_no)
        {
            try
            {
                if (p_output_select_no < Constants.OUTPUT_NUM)
                {
                    cmbbx_output_no.SelectedIndex = p_output_select_no;

                    byte[] setup_data = new byte[Constants.EEPROM_DATA_SIZE];
                    for (int fi = 0; fi < Constants.EEPROM_DATA_SIZE; fi++)
                    {
                        setup_data[fi] = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_setting_select_no, fi];
                    }

                    my_output_setting_pattern_parameter_disp(p_output_select_no, eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + p_output_select_no, Constants.TYPE_INDEX], setup_data);
                }
            }
            catch
            {
            }
        }

        private void my_output_setting_list_disp(bool p_visibled)
        {
            try
            {
                int int_temp = 0;

                // 選択行を記憶
                int select_idx = 0;
                for (int fi = 0; fi < dgv_pattern_set_list.Rows.Count; fi++)
                {
                    if (dgv_pattern_set_list.Rows[fi].Selected == true)
                    {
                        select_idx = fi;
                        break;
                    }
                }
                // リスト一旦クリア
                dgv_pattern_set_list.Rows.Clear();

                for (int output_no = 0; output_no < Constants.OUTPUT_NUM; output_no++)
                {
                    string str_pattern_name = "";
                    string str_assign = "";

                    if (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.TYPE_INDEX] <= Constants.OUTPUT_TYPE_MAX)
                    {
                        str_pattern_name = light_pattern_name[eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.TYPE_INDEX]];
                    }

                    switch (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.TYPE_INDEX])
                    {
                        case Constants.OUTPUT_TYPE_NONE:
                            break;
                        case Constants.OUTPUT_TYPE_ON:
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.INIT_DELAY_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.BRIGHTNESS_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR + "=" + string.Format("{0}", int_temp);
                            break;
                        case Constants.OUTPUT_TYPE_BLINK:
                            if (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.NUM_INDEX] == 0)
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_LOOP_STR;
                            }
                            else
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_ONE_STR;
                            }
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.INIT_DELAY_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.BRIGHTNESS_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE2_INDEX];
                            int_temp = (int_temp << 8) + eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE1_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_ON_TIME_STR + "=" + string.Format("{0:0.00}", (double)int_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE4_INDEX];
                            int_temp = (int_temp << 8) + eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE3_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_OFF_TIME_STR + "=" + string.Format("{0:0.00}", (double)int_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            break;
                        case Constants.OUTPUT_TYPE_SLOW_BLINK:
                            if (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.NUM_INDEX] == 0)
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_LOOP_STR;
                            }
                            else
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_ONE_STR;
                            }
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.INIT_DELAY_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.BRIGHTNESS_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE2_INDEX];
                            int_temp = (int_temp << 8) + eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE1_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_ONOFF_TIME_STR + "=" + string.Format("{0:0.00}", (double)int_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE4_INDEX];
                            int_temp = (int_temp << 8) + eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE3_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_OFF_TIME_STR + "=" + string.Format("{0:0.00}", (double)int_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            break;
                        case Constants.OUTPUT_TYPE_CANDLE:
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.INIT_DELAY_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.BRIGHTNESS_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_STRENGTH_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE1_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_SPEED_STR + "=" + string.Format("{0:#}", int_temp);
                            break;
                        case Constants.OUTPUT_TYPE_FLUORESCENT_LAMP:
                            if (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.NUM_INDEX] == 0)
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_LOOP_STR;
                            }
                            else
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_ONE_STR;
                            }
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.INIT_DELAY_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.BRIGHTNESS_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE1_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_FREQUENCY_STR + "=" + string.Format("{0:#}", int_temp);
                            break;
                        case Constants.OUTPUT_TYPE_MUZZLE_FLASH:
                            if (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.NUM_INDEX] == 0)
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_LOOP_STR;
                            }
                            else
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_ONE_STR;
                            }
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.INIT_DELAY_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.BRIGHTNESS_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE1_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_NUMBER_STR + "=" + string.Format("{0:#}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE3_INDEX];
                            int_temp = (int_temp << 8) + eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE2_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_MUZZLE_FLASH_SPEED_STR + "=" + string.Format("{0:0.00}", (double)int_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE5_INDEX];
                            int_temp = (int_temp << 8) + eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE4_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_MUZZLE_FLASH_INTERVAL_STR + "=" + string.Format("{0:0.00}", (double)int_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            break;
                        case Constants.OUTPUT_TYPE_ROTATIONG_LIGHT:
                            if (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.NUM_INDEX] == 0)
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_LOOP_STR;
                            }
                            else
                            {
                                str_assign += Constants.OUTPUT_LOOP_SETTING_ONE_STR;
                            }
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.INIT_DELAY_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.BRIGHTNESS_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR + "=" + string.Format("{0}", int_temp);
                            int_temp = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_no, Constants.VALUE1_INDEX];
                            str_assign += " " + Constants.OUTPUT_TYPE_PARA_SPEED_STR + "=" + string.Format("{0:#}", int_temp);
                            break;
                    }

                    // リスト表示
                    bool tmp_check_status = true;
                    if ((output_led_on_checkbox & (0x01 << output_no)) == 0)
                    {
                        tmp_check_status = false;
                    }
                    dgv_pattern_set_list.Rows.Add(string.Format("{0}", output_no + 1), tmp_check_status, str_pattern_name, str_assign);


                    // リスト表示
                    listView1.Items[output_no].SubItems[Constants.SETTING_LIST_INDEX_PATTERN].Text = str_pattern_name;
                    listView1.Items[output_no].SubItems[Constants.SETTING_LIST_INDEX_ASSIGN].Text = str_assign;
                }

                //現在位置設定
                if (select_idx >= dgv_pattern_set_list.Rows.Count)
                {
                    select_idx = dgv_pattern_set_list.Rows.Count;
                }
                else if (select_idx < 0)
                {
                    select_idx = 0;
                }
                dgv_pattern_set_list.Rows[select_idx].Selected = true;
            }
            catch
            {
            }
        }

        private void my_output_setting_pattern_parameter_disp(int p_output_no, byte p_pattern_type, byte[] p_data)
        {
            try
            {
                decimal dec_temp;

                if (0 <= p_output_no && p_output_no < Constants.OUTPUT_NUM && p_pattern_type <= Constants.OUTPUT_TYPE_MAX && p_data.Length == Constants.EEPROM_DATA_SIZE && cmbbx_output_pattern.Items.Count == Constants.OUTPUT_TYPE_NUM)
                {
                    cmbbx_output_pattern.SelectedIndex = p_pattern_type;

                    switch (p_pattern_type)
                    {
                        case Constants.OUTPUT_TYPE_NONE:
                            lbl_para1.Visible = false;
                            lbl_para2.Visible = false;
                            lbl_para3.Visible = false;
                            lbl_para4.Visible = false;
                            lbl_para5.Visible = false;
                            lbl_para6.Visible = false;
                            chkbx_loop.Visible = false;
                            num_setup_val_init_delay.Visible = false;
                            num_setup_val_brightness.Visible = false;
                            num_setup_val_brightness_off.Visible = false;
                            num_setup_val_on_time.Visible = false;
                            num_setup_val_off_time.Visible = false;
                            num_setup_val_strength.Visible = false;
                            num_setup_val_speed.Visible = false;
                            num_setup_val_frequency.Visible = false;
                            num_setup_val_number.Visible = false;
                            break;
                        case Constants.OUTPUT_TYPE_ON:
                            lbl_para2.Text = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR;
                            lbl_para3.Text = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR;
                            // 初期ディレイ
                            dec_temp = p_data[Constants.INIT_DELAY_INDEX];
                            if (num_setup_val_init_delay.Minimum <= dec_temp && dec_temp <= num_setup_val_init_delay.Maximum)
                            {
                                num_setup_val_init_delay.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_init_delay.Minimum > dec_temp)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Minimum;
                                }
                                else if (dec_temp > num_setup_val_init_delay.Maximum)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Maximum;
                                }
                            }
                            num_setup_val_init_delay.Location = new Point(Constants.OUTPUT_PARA1_X, Constants.OUTPUT_PARA1_Y);
                            // 輝度
                            dec_temp = p_data[Constants.BRIGHTNESS_INDEX];
                            if (num_setup_val_brightness_off.Minimum <= dec_temp && dec_temp <= num_setup_val_brightness_off.Maximum)
                            {
                                num_setup_val_brightness_off.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_brightness_off.Minimum > dec_temp)
                                {
                                    num_setup_val_brightness_off.Value = num_setup_val_brightness_off.Minimum;
                                }
                                else if (dec_temp > num_setup_val_brightness_off.Maximum)
                                {
                                    num_setup_val_brightness_off.Value = num_setup_val_brightness_off.Maximum;
                                }
                            }
                            num_setup_val_brightness_off.Location = new Point(Constants.OUTPUT_PARA2_X, Constants.OUTPUT_PARA2_Y);
                            lbl_para1.Visible = false;
                            lbl_para2.Visible = true;
                            lbl_para3.Visible = true;
                            lbl_para4.Visible = false;
                            lbl_para5.Visible = false;
                            lbl_para6.Visible = false;
                            chkbx_loop.Visible = false;
                            num_setup_val_init_delay.Visible = true;
                            num_setup_val_brightness.Visible = false;
                            num_setup_val_brightness_off.Visible = true;
                            num_setup_val_on_time.Visible = false;
                            num_setup_val_off_time.Visible = false;
                            num_setup_val_strength.Visible = false;
                            num_setup_val_speed.Visible = false;
                            num_setup_val_frequency.Visible = false;
                            num_setup_val_number.Visible = false;
                            break;
                        case Constants.OUTPUT_TYPE_BLINK:
                            lbl_para1.Text = Constants.OUTPUT_TYPE_PARA_LOOP_STR;
                            lbl_para2.Text = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR;
                            lbl_para3.Text = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR;
                            lbl_para4.Text = Constants.OUTPUT_TYPE_PARA_ON_TIME_STR;
                            lbl_para5.Text = Constants.OUTPUT_TYPE_PARA_OFF_TIME_STR;
                            // 繰り返し
                            if (p_data[Constants.NUM_INDEX] == 0)
                            {
                                chkbx_loop.Checked = true;
                            }
                            else
                            {
                                chkbx_loop.Checked = false;
                            }
                            // 初期ディレイ
                            dec_temp = p_data[Constants.INIT_DELAY_INDEX];
                            if (num_setup_val_init_delay.Minimum <= dec_temp && dec_temp <= num_setup_val_init_delay.Maximum)
                            {
                                num_setup_val_init_delay.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_init_delay.Minimum > dec_temp)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Minimum;
                                }
                                else if (dec_temp > num_setup_val_init_delay.Maximum)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Maximum;
                                }
                            }
                            num_setup_val_init_delay.Location = new Point(Constants.OUTPUT_PARA1_X, Constants.OUTPUT_PARA1_Y);
                            // 輝度
                            dec_temp = p_data[Constants.BRIGHTNESS_INDEX];
                            if (num_setup_val_brightness.Minimum <= dec_temp && dec_temp <= num_setup_val_brightness.Maximum)
                            {
                                num_setup_val_brightness.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_brightness.Minimum > dec_temp)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Minimum;
                                }
                                else if (dec_temp > num_setup_val_brightness.Maximum)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Maximum;
                                }
                            }
                            num_setup_val_brightness.Location = new Point(Constants.OUTPUT_PARA2_X, Constants.OUTPUT_PARA2_Y);
                            // ON Time
                            dec_temp = p_data[Constants.VALUE2_INDEX];
                            dec_temp = (dec_temp * 0x100) + p_data[Constants.VALUE1_INDEX];
                            dec_temp = (dec_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            if (num_setup_val_on_time.Minimum <= dec_temp && dec_temp <= num_setup_val_on_time.Maximum)
                            {
                                num_setup_val_on_time.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_on_time.Minimum > dec_temp)
                                {
                                    num_setup_val_on_time.Value = num_setup_val_on_time.Minimum;
                                }
                                else if (dec_temp > num_setup_val_on_time.Maximum)
                                {
                                    num_setup_val_on_time.Value = num_setup_val_on_time.Maximum;
                                }
                            }
                            num_setup_val_on_time.Location = new Point(Constants.OUTPUT_PARA3_X, Constants.OUTPUT_PARA3_Y);
                            // OFF Time
                            dec_temp = p_data[Constants.VALUE4_INDEX];
                            dec_temp = (dec_temp * 0x100) + p_data[Constants.VALUE3_INDEX];
                            dec_temp = (dec_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            if (num_setup_val_off_time.Minimum <= dec_temp && dec_temp <= num_setup_val_off_time.Maximum)
                            {
                                num_setup_val_off_time.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_off_time.Minimum > dec_temp)
                                {
                                    num_setup_val_off_time.Value = num_setup_val_off_time.Minimum;
                                }
                                else if (dec_temp > num_setup_val_off_time.Maximum)
                                {
                                    num_setup_val_off_time.Value = num_setup_val_off_time.Maximum;
                                }
                            }
                            num_setup_val_off_time.Location = new Point(Constants.OUTPUT_PARA4_X, Constants.OUTPUT_PARA4_Y);

                            lbl_para1.Visible = true;
                            lbl_para2.Visible = true;
                            lbl_para3.Visible = true;
                            lbl_para4.Visible = true;
                            lbl_para5.Visible = true;
                            lbl_para6.Visible = false;
                            chkbx_loop.Visible = true;
                            num_setup_val_init_delay.Visible = true;
                            num_setup_val_brightness.Visible = true;
                            num_setup_val_brightness_off.Visible = false;
                            num_setup_val_on_time.Visible = true;
                            num_setup_val_off_time.Visible = true;
                            num_setup_val_strength.Visible = false;
                            num_setup_val_speed.Visible = false;
                            num_setup_val_frequency.Visible = false;
                            num_setup_val_number.Visible = false;
                            break;
                        case Constants.OUTPUT_TYPE_SLOW_BLINK:
                            lbl_para1.Text = Constants.OUTPUT_TYPE_PARA_LOOP_STR;
                            lbl_para2.Text = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR;
                            lbl_para3.Text = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR;
                            lbl_para4.Text = Constants.OUTPUT_TYPE_PARA_ONOFF_TIME_STR;
                            lbl_para5.Text = Constants.OUTPUT_TYPE_PARA_OFF_TIME_STR;
                            // 繰り返し
                            if (p_data[Constants.NUM_INDEX] == 0)
                            {
                                chkbx_loop.Checked = true;
                            }
                            else
                            {
                                chkbx_loop.Checked = false;
                            }
                            // 初期ディレイ
                            dec_temp = p_data[Constants.INIT_DELAY_INDEX];
                            if (num_setup_val_init_delay.Minimum <= dec_temp && dec_temp <= num_setup_val_init_delay.Maximum)
                            {
                                num_setup_val_init_delay.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_init_delay.Minimum > dec_temp)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Minimum;
                                }
                                else if (dec_temp > num_setup_val_init_delay.Maximum)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Maximum;
                                }
                            }
                            num_setup_val_init_delay.Location = new Point(Constants.OUTPUT_PARA1_X, Constants.OUTPUT_PARA1_Y);
                            // 輝度
                            dec_temp = p_data[Constants.BRIGHTNESS_INDEX];
                            if (num_setup_val_brightness.Minimum <= dec_temp && dec_temp <= num_setup_val_brightness.Maximum)
                            {
                                num_setup_val_brightness.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_brightness.Minimum > dec_temp)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Minimum;
                                }
                                else if (dec_temp > num_setup_val_brightness.Maximum)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Maximum;
                                }
                            }
                            num_setup_val_brightness.Location = new Point(Constants.OUTPUT_PARA2_X, Constants.OUTPUT_PARA2_Y);
                            // 明減 Time
                            dec_temp = p_data[Constants.VALUE2_INDEX];
                            dec_temp = (dec_temp * 0x100) + p_data[Constants.VALUE1_INDEX];
                            dec_temp = (dec_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            if (num_setup_val_on_time.Minimum <= dec_temp && dec_temp <= num_setup_val_on_time.Maximum)
                            {
                                num_setup_val_on_time.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_on_time.Minimum > dec_temp)
                                {
                                    num_setup_val_on_time.Value = num_setup_val_on_time.Minimum;
                                }
                                else if (dec_temp > num_setup_val_on_time.Maximum)
                                {
                                    num_setup_val_on_time.Value = num_setup_val_on_time.Maximum;
                                }
                            }
                            num_setup_val_on_time.Location = new Point(Constants.OUTPUT_PARA3_X, Constants.OUTPUT_PARA3_Y);
                            // OFF Time
                            dec_temp = p_data[Constants.VALUE4_INDEX];
                            dec_temp = (dec_temp * 0x100) + p_data[Constants.VALUE3_INDEX];
                            dec_temp = (dec_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            if (num_setup_val_off_time.Minimum <= dec_temp && dec_temp <= num_setup_val_off_time.Maximum)
                            {
                                num_setup_val_off_time.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_off_time.Minimum > dec_temp)
                                {
                                    num_setup_val_off_time.Value = num_setup_val_off_time.Minimum;
                                }
                                else if (dec_temp > num_setup_val_off_time.Maximum)
                                {
                                    num_setup_val_off_time.Value = num_setup_val_off_time.Maximum;
                                }
                            }
                            num_setup_val_off_time.Location = new Point(Constants.OUTPUT_PARA4_X, Constants.OUTPUT_PARA4_Y);

                            lbl_para1.Visible = true;
                            lbl_para2.Visible = true;
                            lbl_para3.Visible = true;
                            lbl_para4.Visible = true;
                            lbl_para5.Visible = true;
                            lbl_para6.Visible = false;
                            chkbx_loop.Visible = true;
                            num_setup_val_init_delay.Visible = true;
                            num_setup_val_brightness.Visible = true;
                            num_setup_val_brightness_off.Visible = false;
                            num_setup_val_on_time.Visible = true;
                            num_setup_val_off_time.Visible = true;
                            num_setup_val_strength.Visible = false;
                            num_setup_val_speed.Visible = false;
                            num_setup_val_frequency.Visible = false;
                            num_setup_val_number.Visible = false;
                            break;
                        case Constants.OUTPUT_TYPE_CANDLE:
                            lbl_para2.Text = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR;
                            lbl_para3.Text = Constants.OUTPUT_TYPE_PARA_STRENGTH_STR;
                            lbl_para4.Text = Constants.OUTPUT_TYPE_PARA_SPEED_STR;
                            // 繰り返し
                            if (p_data[Constants.NUM_INDEX] == 0)
                            {
                                chkbx_loop.Checked = true;
                            }
                            else
                            {
                                chkbx_loop.Checked = false;
                            }
                            // 初期ディレイ
                            dec_temp = p_data[Constants.INIT_DELAY_INDEX];
                            if (num_setup_val_init_delay.Minimum <= dec_temp && dec_temp <= num_setup_val_init_delay.Maximum)
                            {
                                num_setup_val_init_delay.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_init_delay.Minimum > dec_temp)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Minimum;
                                }
                                else if (dec_temp > num_setup_val_init_delay.Maximum)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Maximum;
                                }
                            }
                            num_setup_val_init_delay.Location = new Point(Constants.OUTPUT_PARA1_X, Constants.OUTPUT_PARA1_Y);
                            // 強さ
                            dec_temp = p_data[Constants.BRIGHTNESS_INDEX];
                            if (num_setup_val_strength.Minimum <= dec_temp && dec_temp <= num_setup_val_strength.Maximum)
                            {
                                num_setup_val_strength.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_strength.Minimum > dec_temp)
                                {
                                    num_setup_val_strength.Value = num_setup_val_strength.Minimum;
                                }
                                else if (dec_temp > num_setup_val_strength.Maximum)
                                {
                                    num_setup_val_strength.Value = num_setup_val_strength.Maximum;
                                }
                            }
                            num_setup_val_strength.Location = new Point(Constants.OUTPUT_PARA2_X, Constants.OUTPUT_PARA2_Y);
                            // 速さ
                            dec_temp = p_data[Constants.VALUE1_INDEX];
                            if (num_setup_val_speed.Minimum <= dec_temp && dec_temp <= num_setup_val_speed.Maximum)
                            {
                                num_setup_val_speed.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_speed.Minimum > dec_temp)
                                {
                                    num_setup_val_speed.Value = num_setup_val_speed.Minimum;
                                }
                                else if (dec_temp > num_setup_val_speed.Maximum)
                                {
                                    num_setup_val_speed.Value = num_setup_val_speed.Maximum;
                                }
                            }
                            num_setup_val_speed.Location = new Point(Constants.OUTPUT_PARA3_X, Constants.OUTPUT_PARA3_Y);

                            lbl_para1.Visible = false;
                            lbl_para2.Visible = true;
                            lbl_para3.Visible = true;
                            lbl_para4.Visible = true;
                            lbl_para5.Visible = false;
                            lbl_para6.Visible = false;
                            chkbx_loop.Visible = false;
                            num_setup_val_init_delay.Visible = true;
                            num_setup_val_brightness.Visible = false;
                            num_setup_val_brightness_off.Visible = false;
                            num_setup_val_on_time.Visible = false;
                            num_setup_val_off_time.Visible = false;
                            num_setup_val_strength.Visible = true;
                            num_setup_val_speed.Visible = true;
                            num_setup_val_frequency.Visible = false;
                            num_setup_val_number.Visible = false;
                            break;
                        case Constants.OUTPUT_TYPE_FLUORESCENT_LAMP:
                            lbl_para1.Text = Constants.OUTPUT_TYPE_PARA_LOOP_STR;
                            lbl_para2.Text = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR;
                            lbl_para3.Text = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR;
                            lbl_para4.Text = Constants.OUTPUT_TYPE_PARA_FREQUENCY_STR;
                            // 繰り返し
                            if (p_data[Constants.NUM_INDEX] == 0)
                            {
                                chkbx_loop.Checked = true;
                            }
                            else
                            {
                                chkbx_loop.Checked = false;
                            }
                            // 初期ディレイ
                            dec_temp = p_data[Constants.INIT_DELAY_INDEX];
                            if (num_setup_val_init_delay.Minimum <= dec_temp && dec_temp <= num_setup_val_init_delay.Maximum)
                            {
                                num_setup_val_init_delay.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_init_delay.Minimum > dec_temp)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Minimum;
                                }
                                else if (dec_temp > num_setup_val_init_delay.Maximum)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Maximum;
                                }
                            }
                            num_setup_val_init_delay.Location = new Point(Constants.OUTPUT_PARA1_X, Constants.OUTPUT_PARA1_Y);
                            // 輝度
                            dec_temp = p_data[Constants.BRIGHTNESS_INDEX];
                            if (num_setup_val_brightness.Minimum <= dec_temp && dec_temp <= num_setup_val_brightness.Maximum)
                            {
                                num_setup_val_brightness.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_brightness.Minimum > dec_temp)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Minimum;
                                }
                                else if (dec_temp > num_setup_val_brightness.Maximum)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Maximum;
                                }
                            }
                            num_setup_val_brightness.Location = new Point(Constants.OUTPUT_PARA2_X, Constants.OUTPUT_PARA2_Y);
                            // 頻度
                            dec_temp = p_data[Constants.VALUE1_INDEX];
                            if (num_setup_val_frequency.Minimum <= dec_temp && dec_temp <= num_setup_val_frequency.Maximum)
                            {
                                num_setup_val_frequency.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_frequency.Minimum > dec_temp)
                                {
                                    num_setup_val_frequency.Value = num_setup_val_frequency.Minimum;
                                }
                                else if (dec_temp > num_setup_val_frequency.Maximum)
                                {
                                    num_setup_val_frequency.Value = num_setup_val_frequency.Maximum;
                                }
                            }
                            num_setup_val_frequency.Location = new Point(Constants.OUTPUT_PARA3_X, Constants.OUTPUT_PARA3_Y);

                            lbl_para1.Visible = true;
                            lbl_para2.Visible = true;
                            lbl_para3.Visible = true;
                            lbl_para4.Visible = true;
                            lbl_para5.Visible = false;
                            lbl_para6.Visible = false;
                            chkbx_loop.Visible = true;
                            num_setup_val_init_delay.Visible = true;
                            num_setup_val_brightness.Visible = true;
                            num_setup_val_brightness_off.Visible = false;
                            num_setup_val_on_time.Visible = false;
                            num_setup_val_off_time.Visible = false;
                            num_setup_val_strength.Visible = false;
                            num_setup_val_speed.Visible = false;
                            num_setup_val_frequency.Visible = true;
                            num_setup_val_number.Visible = false;
                            break;
                        case Constants.OUTPUT_TYPE_MUZZLE_FLASH:
                            lbl_para1.Text = Constants.OUTPUT_TYPE_PARA_LOOP_STR;
                            lbl_para2.Text = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR;
                            lbl_para3.Text = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR;
                            lbl_para4.Text = Constants.OUTPUT_TYPE_PARA_NUMBER_STR;
                            lbl_para5.Text = Constants.OUTPUT_TYPE_PARA_MUZZLE_FLASH_SPEED_STR;
                            lbl_para6.Text = Constants.OUTPUT_TYPE_PARA_MUZZLE_FLASH_INTERVAL_STR;
                            // 繰り返し
                            if (p_data[Constants.NUM_INDEX] == 0)
                            {
                                chkbx_loop.Checked = true;
                            }
                            else
                            {
                                chkbx_loop.Checked = false;
                            }
                            // 初期ディレイ
                            dec_temp = p_data[Constants.INIT_DELAY_INDEX];
                            if (num_setup_val_init_delay.Minimum <= dec_temp && dec_temp <= num_setup_val_init_delay.Maximum)
                            {
                                num_setup_val_init_delay.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_init_delay.Minimum > dec_temp)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Minimum;
                                }
                                else if (dec_temp > num_setup_val_init_delay.Maximum)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Maximum;
                                }
                            }
                            num_setup_val_init_delay.Location = new Point(Constants.OUTPUT_PARA1_X, Constants.OUTPUT_PARA1_Y);
                            // 輝度
                            dec_temp = p_data[Constants.BRIGHTNESS_INDEX];
                            if (num_setup_val_brightness.Minimum <= dec_temp && dec_temp <= num_setup_val_brightness.Maximum)
                            {
                                num_setup_val_brightness.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_brightness.Minimum > dec_temp)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Minimum;
                                }
                                else if (dec_temp > num_setup_val_brightness.Maximum)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Maximum;
                                }
                            }
                            num_setup_val_brightness.Location = new Point(Constants.OUTPUT_PARA2_X, Constants.OUTPUT_PARA2_Y);
                            // 点射数
                            dec_temp = p_data[Constants.VALUE1_INDEX];
                            if (num_setup_val_number.Minimum <= dec_temp && dec_temp <= num_setup_val_number.Maximum)
                            {
                                num_setup_val_number.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_number.Minimum > dec_temp)
                                {
                                    num_setup_val_number.Value = num_setup_val_number.Minimum;
                                }
                                else if (dec_temp > num_setup_val_number.Maximum)
                                {
                                    num_setup_val_number.Value = num_setup_val_number.Maximum;
                                }
                            }
                            num_setup_val_number.Location = new Point(Constants.OUTPUT_PARA3_X, Constants.OUTPUT_PARA3_Y);
                            // 点射速度 Time
                            dec_temp = p_data[Constants.VALUE3_INDEX];
                            dec_temp = (dec_temp * 0x100) + p_data[Constants.VALUE2_INDEX];
                            dec_temp = (dec_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            if (num_setup_val_on_time.Minimum <= dec_temp && dec_temp <= num_setup_val_on_time.Maximum)
                            {
                                num_setup_val_on_time.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_on_time.Minimum > dec_temp)
                                {
                                    num_setup_val_on_time.Value = num_setup_val_on_time.Minimum;
                                }
                                else if (dec_temp > num_setup_val_on_time.Maximum)
                                {
                                    num_setup_val_on_time.Value = num_setup_val_on_time.Maximum;
                                }
                            }
                            num_setup_val_on_time.Location = new Point(Constants.OUTPUT_PARA4_X, Constants.OUTPUT_PARA4_Y);
                            // 点射間隔 Time
                            dec_temp = p_data[Constants.VALUE5_INDEX];
                            dec_temp = (dec_temp * 0x100) + p_data[Constants.VALUE4_INDEX];
                            dec_temp = (dec_temp / Constants.OUTPUT_PARA_TIME_DIV);
                            if (num_setup_val_off_time.Minimum <= dec_temp && dec_temp <= num_setup_val_off_time.Maximum)
                            {
                                num_setup_val_off_time.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_off_time.Minimum > dec_temp)
                                {
                                    num_setup_val_off_time.Value = num_setup_val_off_time.Minimum;
                                }
                                else if (dec_temp > num_setup_val_off_time.Maximum)
                                {
                                    num_setup_val_off_time.Value = num_setup_val_off_time.Maximum;
                                }
                            }
                            num_setup_val_off_time.Location = new Point(Constants.OUTPUT_PARA5_X, Constants.OUTPUT_PARA5_Y);

                            lbl_para1.Visible = true;
                            lbl_para2.Visible = true;
                            lbl_para3.Visible = true;
                            lbl_para4.Visible = true;
                            lbl_para5.Visible = true;
                            lbl_para6.Visible = true;
                            chkbx_loop.Visible = true;
                            num_setup_val_init_delay.Visible = true;
                            num_setup_val_brightness.Visible = true;
                            num_setup_val_brightness_off.Visible = false;
                            num_setup_val_on_time.Visible = true;
                            num_setup_val_off_time.Visible = true;
                            num_setup_val_strength.Visible = false;
                            num_setup_val_speed.Visible = false;
                            num_setup_val_frequency.Visible = false;
                            num_setup_val_number.Visible = true;
                            break;
                        case Constants.OUTPUT_TYPE_ROTATIONG_LIGHT:
                            lbl_para1.Text = Constants.OUTPUT_TYPE_PARA_LOOP_STR;
                            lbl_para2.Text = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_STR;
                            lbl_para3.Text = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_STR;
                            lbl_para4.Text = Constants.OUTPUT_TYPE_PARA_SPEED_STR;
                            // 繰り返し
                            if (p_data[Constants.NUM_INDEX] == 0)
                            {
                                chkbx_loop.Checked = true;
                            }
                            else
                            {
                                chkbx_loop.Checked = false;
                            }
                            // 初期ディレイ
                            dec_temp = p_data[Constants.INIT_DELAY_INDEX];
                            if (num_setup_val_init_delay.Minimum <= dec_temp && dec_temp <= num_setup_val_init_delay.Maximum)
                            {
                                num_setup_val_init_delay.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_init_delay.Minimum > dec_temp)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Minimum;
                                }
                                else if (dec_temp > num_setup_val_init_delay.Maximum)
                                {
                                    num_setup_val_init_delay.Value = num_setup_val_init_delay.Maximum;
                                }
                            }
                            num_setup_val_init_delay.Location = new Point(Constants.OUTPUT_PARA1_X, Constants.OUTPUT_PARA1_Y);
                            // 輝度
                            dec_temp = p_data[Constants.BRIGHTNESS_INDEX];
                            if (num_setup_val_brightness.Minimum <= dec_temp && dec_temp <= num_setup_val_brightness.Maximum)
                            {
                                num_setup_val_brightness.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_brightness.Minimum > dec_temp)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Minimum;
                                }
                                else if (dec_temp > num_setup_val_brightness.Maximum)
                                {
                                    num_setup_val_brightness.Value = num_setup_val_brightness.Maximum;
                                }
                            }
                            num_setup_val_brightness.Location = new Point(Constants.OUTPUT_PARA2_X, Constants.OUTPUT_PARA2_Y);
                            // 速さ
                            dec_temp = p_data[Constants.VALUE1_INDEX];
                            if (num_setup_val_speed.Minimum <= dec_temp && dec_temp <= num_setup_val_speed.Maximum)
                            {
                                num_setup_val_speed.Value = dec_temp;
                            }
                            else
                            {
                                if (num_setup_val_speed.Minimum > dec_temp)
                                {
                                    num_setup_val_speed.Value = num_setup_val_speed.Minimum;
                                }
                                else if (dec_temp > num_setup_val_speed.Maximum)
                                {
                                    num_setup_val_speed.Value = num_setup_val_speed.Maximum;
                                }
                            }
                            num_setup_val_speed.Location = new Point(Constants.OUTPUT_PARA3_X, Constants.OUTPUT_PARA3_Y);

                            lbl_para1.Visible = true;
                            lbl_para2.Visible = true;
                            lbl_para3.Visible = true;
                            lbl_para4.Visible = true;
                            lbl_para5.Visible = false;
                            lbl_para6.Visible = false;
                            chkbx_loop.Visible = true;
                            num_setup_val_init_delay.Visible = true;
                            num_setup_val_brightness.Visible = true;
                            num_setup_val_brightness_off.Visible = false;
                            num_setup_val_on_time.Visible = false;
                            num_setup_val_off_time.Visible = false;
                            num_setup_val_strength.Visible = false;
                            num_setup_val_speed.Visible = true;
                            num_setup_val_frequency.Visible = false;
                            num_setup_val_number.Visible = false;
                            break;
                    }
                }
            }
            catch
            {
            }
        }

        private void update_btn_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show("ファームウェアの書き換えを行いますか？\nこの処理はマニュアルを読みながら行って下さい。", "ファームウェア書き換え", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);
            if (result == DialogResult.Yes)
            {
                Reset_btn_pressed = true;

                string path = Path.Combine(System.Environment.CurrentDirectory, Constants.APP_UPDATE_TOOL_FILE_NAME);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = path;
                Process p = System.Diagnostics.Process.Start(psi);
            }
        }

        private void btn_sw_setting_set_Click(object sender, EventArgs e)
        {
            try
            {
                DialogResult result = MessageBox.Show(Constants.SW_SETTING_REWRITE_CONFIRM_STR, Constants.DIALOG_CONFIRM_TITLE_STR, MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);
                if (result == DialogResult.Yes)
                {
                    sw_setting_rewrite_val = sw_pattern_value[cmbbx_sw_pattern.SelectedIndex];

                    sw_setting_pressed = true;
                }
            }
            catch
            {
            }
        }

        private void btn_output_setting_set_Click(object sender, EventArgs e)
        {
            bool rewrite_stop_flag = false;
            try
            {
                DialogResult result = MessageBox.Show(Constants.OUTPUT_SETTING_REWRITE_CONFIRM_STR, Constants.DIALOG_CONFIRM_TITLE_STR, MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);
                if (result == DialogResult.Yes)
                {
                    output_setting_select_no = (byte)(cmbbx_output_no.SelectedIndex & 0xFF);
                    output_setting_rewrite_val[Constants.TYPE_INDEX] = light_pattern_value[cmbbx_output_pattern.SelectedIndex];
                    for (int fi = (Constants.TYPE_INDEX+1); fi < Constants.EEPROM_DATA_SIZE; fi++)
                    {
                        output_setting_rewrite_val[fi] = 0;
                    }

                    // 回転灯から他の設定に書き換えの場合は、回転灯設定が無効になるメッセージを表示
                    if (output_setting_rewrite_val[Constants.TYPE_INDEX] != Constants.OUTPUT_TYPE_ROTATIONG_LIGHT)
                    {
                        string warning_msg = "";
                        if (output_setting_select_no < Constants.OUTPUT_TYPE_ROTATIONG_LIGHT_NUM)
                        {
                            if (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + 0, Constants.TYPE_INDEX] == Constants.OUTPUT_TYPE_ROTATIONG_LIGHT
                                || eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + 1, Constants.TYPE_INDEX] == Constants.OUTPUT_TYPE_ROTATIONG_LIGHT
                                || eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + 2, Constants.TYPE_INDEX] == Constants.OUTPUT_TYPE_ROTATIONG_LIGHT)
                            {
                                warning_msg = Constants.ROTATIONG_LIGHT_SETTING_REWRITE_CONFIRM_STR3;
                            }
                        }
                        else
                        {
                            if (eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + 3, Constants.TYPE_INDEX] == Constants.OUTPUT_TYPE_ROTATIONG_LIGHT
                                || eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + 4, Constants.TYPE_INDEX] == Constants.OUTPUT_TYPE_ROTATIONG_LIGHT
                                || eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + 5, Constants.TYPE_INDEX] == Constants.OUTPUT_TYPE_ROTATIONG_LIGHT)
                            {
                                warning_msg = Constants.ROTATIONG_LIGHT_SETTING_REWRITE_CONFIRM_STR4;
                            }
                        }

                        // 回転灯設定からの書き換え？
                        if (warning_msg != "")
                        {   // 回転灯設定からの書き換えの場合は、注意ダイアログ表示
                            result = MessageBox.Show(warning_msg, Constants.DIALOG_CONFIRM_TITLE_STR, MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);
                            if (result == DialogResult.Yes)
                            {   // 
                                output_setting_rotationg_light_rewrite_flag = true;
                            }
                            else
                            {   // 書き換え中止
                                rewrite_stop_flag = true;
                            }
                        }
                    }

                    int int_temp;
                    decimal dec_temp;
                    // パラメータ取得
                    switch (output_setting_rewrite_val[Constants.TYPE_INDEX])
                    {
                        case Constants.OUTPUT_TYPE_NONE:
                            break;
                        case Constants.OUTPUT_TYPE_ON:
                            int_temp = (int)num_setup_val_init_delay.Value;
                            output_setting_rewrite_val[Constants.INIT_DELAY_INDEX] = (byte)(int_temp & 0xFF);
                            int_temp = (int)num_setup_val_brightness_off.Value;
                            output_setting_rewrite_val[Constants.BRIGHTNESS_INDEX] = (byte)(int_temp & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_BLINK:
                            if(chkbx_loop.Checked == false)
                            {
                                output_setting_rewrite_val[Constants.NUM_INDEX] = 1;
                            }
                            int_temp = (int)num_setup_val_init_delay.Value;
                            output_setting_rewrite_val[Constants.INIT_DELAY_INDEX] = (byte)(int_temp & 0xFF);
                            int_temp = (int)num_setup_val_brightness.Value;
                            output_setting_rewrite_val[Constants.BRIGHTNESS_INDEX] = (byte)(int_temp & 0xFF);
                            dec_temp = num_setup_val_on_time.Value;
                            int_temp = (int)(dec_temp * Constants.OUTPUT_PARA_TIME_MUL);
                            output_setting_rewrite_val[Constants.VALUE1_INDEX] = (byte)(int_temp & 0xFF);
                            output_setting_rewrite_val[Constants.VALUE2_INDEX] = (byte)((int_temp >> 8) & 0xFF);
                            dec_temp = num_setup_val_off_time.Value;
                            int_temp = (int)(dec_temp * Constants.OUTPUT_PARA_TIME_MUL);
                            output_setting_rewrite_val[Constants.VALUE3_INDEX] = (byte)(int_temp & 0xFF);
                            output_setting_rewrite_val[Constants.VALUE4_INDEX] = (byte)((int_temp >> 8) & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_SLOW_BLINK:
                            if (chkbx_loop.Checked == false)
                            {
                                output_setting_rewrite_val[Constants.NUM_INDEX] = 1;
                            }
                            int_temp = (int)num_setup_val_init_delay.Value;
                            output_setting_rewrite_val[Constants.INIT_DELAY_INDEX] = (byte)(int_temp & 0xFF);
                            int_temp = (int)num_setup_val_brightness.Value;
                            output_setting_rewrite_val[Constants.BRIGHTNESS_INDEX] = (byte)(int_temp & 0xFF);
                            dec_temp = num_setup_val_on_time.Value;
                            int_temp = (int)(dec_temp * Constants.OUTPUT_PARA_TIME_MUL);
                            output_setting_rewrite_val[Constants.VALUE1_INDEX] = (byte)(int_temp & 0xFF);
                            output_setting_rewrite_val[Constants.VALUE2_INDEX] = (byte)((int_temp >> 8) & 0xFF);
                            dec_temp = num_setup_val_off_time.Value;
                            int_temp = (int)(dec_temp * Constants.OUTPUT_PARA_TIME_MUL);
                            output_setting_rewrite_val[Constants.VALUE3_INDEX] = (byte)(int_temp & 0xFF);
                            output_setting_rewrite_val[Constants.VALUE4_INDEX] = (byte)((int_temp >> 8) & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_CANDLE:
                            if (chkbx_loop.Checked == false)
                            {
                                output_setting_rewrite_val[Constants.NUM_INDEX] = 1;
                            }
                            int_temp = (int)num_setup_val_init_delay.Value;
                            output_setting_rewrite_val[Constants.INIT_DELAY_INDEX] = (byte)(int_temp & 0xFF);
                            dec_temp = num_setup_val_strength.Value;
                            int_temp = (int)(dec_temp);
                            output_setting_rewrite_val[Constants.BRIGHTNESS_INDEX] = (byte)(int_temp & 0xFF);
                            dec_temp = num_setup_val_speed.Value;
                            int_temp = (int)(dec_temp);
                            output_setting_rewrite_val[Constants.VALUE1_INDEX] = (byte)(int_temp & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_FLUORESCENT_LAMP:
                            if (chkbx_loop.Checked == false)
                            {
                                output_setting_rewrite_val[Constants.NUM_INDEX] = 1;
                            }
                            int_temp = (int)num_setup_val_init_delay.Value;
                            output_setting_rewrite_val[Constants.INIT_DELAY_INDEX] = (byte)(int_temp & 0xFF);
                            int_temp = (int)num_setup_val_brightness.Value;
                            output_setting_rewrite_val[Constants.BRIGHTNESS_INDEX] = (byte)(int_temp & 0xFF);
                            dec_temp = num_setup_val_frequency.Value;
                            int_temp = (int)(dec_temp);
                            output_setting_rewrite_val[Constants.VALUE1_INDEX] = (byte)(int_temp & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_MUZZLE_FLASH:
                            if (chkbx_loop.Checked == false)
                            {
                                output_setting_rewrite_val[Constants.NUM_INDEX] = 1;
                            }
                            int_temp = (int)num_setup_val_init_delay.Value;
                            output_setting_rewrite_val[Constants.INIT_DELAY_INDEX] = (byte)(int_temp & 0xFF);
                            int_temp = (int)num_setup_val_brightness.Value;
                            output_setting_rewrite_val[Constants.BRIGHTNESS_INDEX] = (byte)(int_temp & 0xFF);
                            dec_temp = num_setup_val_number.Value;
                            int_temp = (int)(dec_temp);
                            output_setting_rewrite_val[Constants.VALUE1_INDEX] = (byte)(int_temp & 0xFF);
                            dec_temp = num_setup_val_on_time.Value;
                            int_temp = (int)(dec_temp * Constants.OUTPUT_PARA_TIME_MUL);
                            output_setting_rewrite_val[Constants.VALUE2_INDEX] = (byte)(int_temp & 0xFF);
                            output_setting_rewrite_val[Constants.VALUE3_INDEX] = (byte)((int_temp >> 8) & 0xFF);
                            dec_temp = num_setup_val_off_time.Value;
                            int_temp = (int)(dec_temp * Constants.OUTPUT_PARA_TIME_MUL);
                            output_setting_rewrite_val[Constants.VALUE4_INDEX] = (byte)(int_temp & 0xFF);
                            output_setting_rewrite_val[Constants.VALUE5_INDEX] = (byte)((int_temp >> 8) & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_ROTATIONG_LIGHT:
                            string msg_str = "";
                            if (output_setting_select_no < Constants.OUTPUT_TYPE_ROTATIONG_LIGHT_NUM)
                            {
                                msg_str = Constants.ROTATIONG_LIGHT_SETTING_REWRITE_CONFIRM_STR1;
                            }
                            else
                            {
                                msg_str = Constants.ROTATIONG_LIGHT_SETTING_REWRITE_CONFIRM_STR2;
                            }
                            result = MessageBox.Show(msg_str, Constants.DIALOG_CONFIRM_TITLE_STR, MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);
                            if (result == DialogResult.Yes)
                            {   // 書き換え実行
                                if (chkbx_loop.Checked == false)
                                {
                                    output_setting_rewrite_val[Constants.NUM_INDEX] = 1;
                                }
                                int_temp = (int)num_setup_val_init_delay.Value;
                                output_setting_rewrite_val[Constants.INIT_DELAY_INDEX] = (byte)(int_temp & 0xFF);
                                int_temp = (int)num_setup_val_brightness.Value;
                                output_setting_rewrite_val[Constants.BRIGHTNESS_INDEX] = (byte)(int_temp & 0xFF);
                                dec_temp = num_setup_val_speed.Value;
                                int_temp = (int)(dec_temp);
                                output_setting_rewrite_val[Constants.VALUE1_INDEX] = (byte)(int_temp & 0xFF);

                                output_setting_rotationg_light_rewrite_flag = true;
                            }
                            else
                            {   // 書き換え中止
                                rewrite_stop_flag = true;
                            }
                            break;
                    }

                    if (rewrite_stop_flag == false)
                    {
                        // LED ON check Box設定値取得
                        int temp_rewrite_val = 0;
                        for (int output_no = 0; output_no < Constants.OUTPUT_NUM; output_no++)
                        {
                            if (dgv_pattern_set_list[dgv_pattern_set_list.Columns["chkbx_LED_ON"].Index, output_no].Value != null)
                            {
                                bool chk = (bool)(dgv_pattern_set_list[dgv_pattern_set_list.Columns["chkbx_LED_ON"].Index, output_no].Value);
                                if (chk == true)
                                {
                                    temp_rewrite_val = (temp_rewrite_val | (0x01 << output_no));
                                }
                            }
                        }
                        output_led_on_checkbox_rewrite_val = (byte)(temp_rewrite_val & 0xFF);

                        output_setting_pressed = true;
                    }
                }
            }
            catch
            {
            }
        }

        private void cmbbx_output_no_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {
                output_setting_select_no = (byte)(cmbbx_output_no.SelectedIndex & 0xFF);

                byte[] setup_data = new byte[Constants.EEPROM_DATA_SIZE];
                for (int fi = 0; fi < Constants.EEPROM_DATA_SIZE; fi++)
                {
                    setup_data[fi] = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_setting_select_no, fi];
                }

                my_output_setting_pattern_parameter_disp(output_setting_select_no, eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_setting_select_no, Constants.TYPE_INDEX], setup_data);

            }
            catch
            {
            }
        }

        private void cmbbx_output_pattern_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {
                byte output_pattern_now_setup = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_setting_select_no, Constants.TYPE_INDEX];
                byte output_pattern_change_setup = (byte)(cmbbx_output_pattern.SelectedIndex & 0xFF);
                byte[] setup_data = new byte[Constants.EEPROM_DATA_SIZE];

                setup_data[Constants.TYPE_INDEX] = output_pattern_change_setup;
                if (output_pattern_now_setup == output_pattern_change_setup)
                {   // パターンタイプが設定値と同じ 設定値を表示
                    for (int fi = 0; fi < Constants.EEPROM_PARA_SIZE; fi++ )
                    {
                        setup_data[Constants.TYPE_INDEX + 1 + fi] = eeprom_data[Constants.EEPROM_ADR_OUTPUT_TOP + output_setting_select_no, Constants.TYPE_INDEX + 1 + fi];
                    }
                }
                else
                {   // パターンタイプが設定値と違う　デフォルト値を表示
                    switch (setup_data[Constants.TYPE_INDEX])
                    {
                        case Constants.OUTPUT_TYPE_NONE:
                            for (int fi = 0; fi < Constants.EEPROM_PARA_SIZE; fi++)
                            {
                                setup_data[Constants.TYPE_INDEX + 1 + fi] = 0;
                            }
                            break;
                        case Constants.OUTPUT_TYPE_ON:
                            setup_data[Constants.INIT_DELAY_INDEX] = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_DEFAULT;
                            setup_data[Constants.BRIGHTNESS_INDEX] = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_DEFAULT;
                            break;
                        case Constants.OUTPUT_TYPE_BLINK:
                            setup_data[Constants.NUM_INDEX] = Constants.OUTPUT_TYPE_PARA_LOOP_DEFAULT;
                            setup_data[Constants.INIT_DELAY_INDEX] = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_DEFAULT;
                            setup_data[Constants.BRIGHTNESS_INDEX] = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_DEFAULT;
                            setup_data[Constants.VALUE1_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_ON_TIME_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE2_INDEX] = (byte)((Constants.OUTPUT_TYPE_PARA_ON_TIME_DEFAULT >> 8) & 0xFF);
                            setup_data[Constants.VALUE3_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_OFF_TIME_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE4_INDEX] = (byte)((Constants.OUTPUT_TYPE_PARA_OFF_TIME_DEFAULT >> 8) & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_SLOW_BLINK:
                            setup_data[Constants.NUM_INDEX] = Constants.OUTPUT_TYPE_PARA_LOOP_DEFAULT;
                            setup_data[Constants.INIT_DELAY_INDEX] = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_DEFAULT;
                            setup_data[Constants.BRIGHTNESS_INDEX] = Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_DEFAULT;
                            setup_data[Constants.VALUE1_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_ONOFF_TIME_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE2_INDEX] = (byte)((Constants.OUTPUT_TYPE_PARA_ONOFF_TIME_DEFAULT >> 8) & 0xFF);
                            setup_data[Constants.VALUE3_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_OFF_TIME_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE4_INDEX] = (byte)((Constants.OUTPUT_TYPE_PARA_OFF_TIME_DEFAULT >> 8) & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_CANDLE:
                            setup_data[Constants.NUM_INDEX] = Constants.OUTPUT_TYPE_PARA_LOOP_DEFAULT;
                            setup_data[Constants.INIT_DELAY_INDEX] = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_DEFAULT;
                            setup_data[Constants.BRIGHTNESS_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_STRENGTH_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE1_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_SPEED_DEFAULT & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_FLUORESCENT_LAMP:
                            setup_data[Constants.NUM_INDEX] = Constants.OUTPUT_TYPE_PARA_LOOP_DEFAULT;
                            setup_data[Constants.INIT_DELAY_INDEX] = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_DEFAULT;
                            setup_data[Constants.BRIGHTNESS_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE1_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_FREQUENCY_DEFAULT & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_MUZZLE_FLASH:
                            setup_data[Constants.NUM_INDEX] = Constants.OUTPUT_TYPE_PARA_LOOP_DEFAULT;
                            setup_data[Constants.INIT_DELAY_INDEX] = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_DEFAULT;
                            setup_data[Constants.BRIGHTNESS_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE1_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_NUMBER_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE2_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_MUZZLE_FLASH_SPEED_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE3_INDEX] = (byte)((Constants.OUTPUT_TYPE_PARA_MUZZLE_FLASH_SPEED_DEFAULT >> 8) & 0xFF);
                            setup_data[Constants.VALUE4_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_MUZZLE_FLASH_INTERVAL_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE5_INDEX] = (byte)((Constants.OUTPUT_TYPE_PARA_MUZZLE_FLASH_INTERVAL_DEFAULT >> 8) & 0xFF);
                            break;
                        case Constants.OUTPUT_TYPE_ROTATIONG_LIGHT:
                            setup_data[Constants.NUM_INDEX] = Constants.OUTPUT_TYPE_PARA_LOOP_DEFAULT;
                            setup_data[Constants.INIT_DELAY_INDEX] = Constants.OUTPUT_TYPE_PARA_INIT_DELAY_DEFAULT;
                            setup_data[Constants.BRIGHTNESS_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_BRIGHTNESS_DEFAULT & 0xFF);
                            setup_data[Constants.VALUE1_INDEX] = (byte)(Constants.OUTPUT_TYPE_PARA_SPEED_DEFAULT & 0xFF);
                            break;
                    }
                }

                my_output_setting_pattern_parameter_disp(output_setting_select_no, output_pattern_change_setup, setup_data);

            }
            catch
            {
            }
        }

        private void btn_setup_export_Click(object sender, EventArgs e)
        {
            try
            {
                saveFileDialog1.Title = "Save As...";
                saveFileDialog1.Filter = "DAT file(*.dat)|*.dat|All file(*.*)|*.*";

                DialogResult dr = saveFileDialog1.ShowDialog();
                if (dr == DialogResult.OK)
                {
                    my_setup_file_save(saveFileDialog1.FileName);
                }
            }
            catch
            {
            }
        }

        private int my_setup_file_save(string file_name)
        {
            int ret = -1;
            try
            {
                System.IO.FileStream fs = null;

                try
                {
                    fs = new System.IO.FileStream(file_name, System.IO.FileMode.Create);

                    // ヘッダ
                    fs.Write(setting_file_header, 0, setting_file_header.Length);
                    // 製品型番
                    fs.Write(setting_file_model_name, 0, setting_file_model_name.Length);
                    // 入力設定
                    fs.WriteByte(eeprom_data_sw);
                    // 出力設定
                    byte[] byte_buff = new byte[Constants.OUTPUT_NUM * Constants.EEPROM_DATA_SIZE];
                    for (int fi = 0; fi < Constants.OUTPUT_NUM; fi++)
                    {
                        for (int fj = 0; fj < Constants.EEPROM_DATA_SIZE; fj++)
                        {
                            byte_buff[(Constants.EEPROM_DATA_SIZE * fi) + fj] = eeprom_data[fi, fj];
                        }
                    }
                    fs.Write(byte_buff, 0, Constants.OUTPUT_NUM * Constants.EEPROM_DATA_SIZE);

                    ret = 0;
                }
                catch
                {
                }
                finally
                {
                    if (fs != null)
                    {
                        fs.Close();
                        fs.Dispose();
                    }
                }
            }
            catch
            {
            }
            return ret;
        }

        private void btn_setup_import_Click(object sender, EventArgs e)
        {
            int i_ret = 0;
            try
            {
                openFileDialog1.Title = "Open...";
                openFileDialog1.Filter = "DAT file(*.dat)|*.dat|All file(*.*)|*.*";

                DialogResult dr = openFileDialog1.ShowDialog();
                if (dr == DialogResult.OK)
                {
                    i_ret = my_setup_file_read(openFileDialog1.FileName);

                    if (i_ret == 0)
                    {
                        DialogResult result = MessageBox.Show(Constants.IMPORT_SETTING_REWRITE_CONFIRM_STR, Constants.DIALOG_CONFIRM_TITLE_STR, MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);
                        if (result == DialogResult.Yes)
                        {
                            import_setting_pressed = true;
                        }
                    }
                    else
                    {
                        DialogResult result = MessageBox.Show(Constants.IMPORT_SETTING_READ_ERROR_STR, Constants.DIALOG_ERROR_TITLE_STR, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
            catch
            {
            }
        }

        private int my_setup_file_read(string file_name)
        {
            int ret = -1;
            try
            {
                System.IO.FileStream fs = null;

                try
                {
                    fs = new System.IO.FileStream(file_name, System.IO.FileMode.Open);

                    byte[] bs = new byte[fs.Length];
                    fs.Read(bs, 0, bs.Length);

                    // サイズチェック ヘッダサイズ+製品型番サイズ以上
                    if (fs.Length >= (Constants.SETTING_FILE_HEADER_SIZE + Constants.SETTING_FILE_MODEL_NAME_SIZE))
                    {
                        // 全サイズチェック
                        if (fs.Length == bs[Constants.SETTING_FILE_HEADER_TOTAL_SIZE_INDEX])
                        {
                            // ヘッダサイズ、型番サイズチェック
                            if (bs[Constants.SETTING_FILE_HEADER_HEADER_SIZE_INDEX] == Constants.SETTING_FILE_HEADER_SIZE
                                && bs[Constants.SETTING_FILE_HEADER_MODEL_NAME_SIZE_INDEX] == Constants.SETTING_FILE_MODEL_NAME_SIZE)
                            {
                                // ヘッダサイズ+型番サイズ+入力設定全サイズ+出力設定全サイズと全サイズ一致？
                                int total_size = bs[Constants.SETTING_FILE_HEADER_HEADER_SIZE_INDEX] + bs[Constants.SETTING_FILE_HEADER_MODEL_NAME_SIZE_INDEX] + (bs[Constants.SETTING_FILE_HEADER_INPUT_SIZE_INDEX] * bs[Constants.SETTING_FILE_HEADER_INPUT_NUM_INDEX]) + (bs[Constants.SETTING_FILE_HEADER_OUTPUT_SIZE_INDEX] * bs[Constants.SETTING_FILE_HEADER_OUTPUT_NUM_INDEX]);
                                if (bs[Constants.SETTING_FILE_HEADER_TOTAL_SIZE_INDEX] == total_size)
                                {
                                    // 入力数、出力数チェック
                                    if (bs[Constants.SETTING_FILE_HEADER_INPUT_NUM_INDEX] == Constants.INPUT_NUM && bs[Constants.SETTING_FILE_HEADER_OUTPUT_NUM_INDEX] == Constants.OUTPUT_NUM)
                                    {
                                        // 入力設定サイズ、出力設定サイズチェック
                                        if (bs[Constants.SETTING_FILE_HEADER_OUTPUT_SIZE_INDEX] == Constants.EEPROM_DATA_SIZE)
                                        {
                                            int data_idx = bs[Constants.SETTING_FILE_HEADER_HEADER_SIZE_INDEX] + bs[Constants.SETTING_FILE_HEADER_MODEL_NAME_SIZE_INDEX];
                                            
                                            // 入力設定読み込み
                                            import_eeprom_data_sw = bs[data_idx++];

                                            // 出力設定読み込み
                                            for (int fi = 0; fi < Constants.OUTPUT_NUM; fi++)
                                            {
                                                for (int fj = 0; fj < Constants.EEPROM_DATA_SIZE; fj++)
                                                {
                                                    import_eeprom_data[fi, fj] = bs[data_idx++];
                                                }
                                            }

                                            ret = 0;
                                        }
                                    }
                                }
                            }
                        }
                    }

                }
                catch
                {
                }
                finally
                {
                    if (fs != null)
                    {
                        fs.Close();
                        fs.Dispose();
                    }
                }
            }
            catch
            {
            }
            return ret;
        }

        private void btn_setup_init_Click(object sender, EventArgs e)
        {
            try
            {
                DialogResult result = MessageBox.Show(Constants.DEFAULT_SETTING_REWRITE_CONFIRM_STR, Constants.DIALOG_CONFIRM_TITLE_STR, MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);
                if (result == DialogResult.Yes)
                {
                    setup_default_set = true;
                }
            }
            catch
            {
            }
        }

        private void dgv_pattern_set_list_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            try
            {
                int click_idx = e.RowIndex;
                cmbbx_output_no.SelectedIndex = click_idx;
            }
            catch
            {
            }
        }
        

        //-------------------------------------------------------END CUT AND PASTE BLOCK-------------------------------------------------------------------------------------
        //-------------------------------------------------------------------------------------------------------------------------------------------------------------------
    } //public partial class Form1 : Form
    static class Constants
    {
        public const string APP_UPDATE_TOOL_FILE_NAME = "MMLB_UpdateTool.exe";
        public const string FIRMWARE_VERSION_STR = "FW Version : ";    /* ファームウェアバージョン文字 */
        public const string DIALOG_CONFIRM_TITLE_STR = "確認";
        public const string DIALOG_ERROR_TITLE_STR = "異常";
        public const string SW_SETTING_REWRITE_CONFIRM_STR = "SW設定の書き換えを行いますか？";
        public const string OUTPUT_SETTING_REWRITE_CONFIRM_STR = "出力設定の書き換えを行いますか？";
        public const string ROTATIONG_LIGHT_SETTING_REWRITE_CONFIRM_STR1 = "回転灯の設定を行います。出力１～３を回転灯の設定に書き換えを行いますか？";
        public const string ROTATIONG_LIGHT_SETTING_REWRITE_CONFIRM_STR2 = "回転灯の設定を行います。出力４～６を回転灯の設定に書き換えを行いますか？";
        public const string ROTATIONG_LIGHT_SETTING_REWRITE_CONFIRM_STR3 = "回転灯の設定から他の設定に書き換えると、出力１～３を回転灯の設定が無効になります。よろしいですか？";
        public const string ROTATIONG_LIGHT_SETTING_REWRITE_CONFIRM_STR4 = "回転灯の設定から他の設定に書き換えると、出力４～６を回転灯の設定が無効になります。よろしいですか？";

        public const string IMPORT_SETTING_REWRITE_CONFIRM_STR = "ファイルを読み込みました。設定を書き換えますか？";
        public const string IMPORT_SETTING_READ_ERROR_STR = "ファイル読み込み異常";
        public const string DEFAULT_SETTING_REWRITE_CONFIRM_STR = "設定を初期値に書き換えますか？";

        public const int NUM_OF_PINS = 7;
        public const int OUTPUT_NUM = 6;      // 
        public const int INPUT_NUM = 1;      // 
        
        public const int EEPROM_ADR_OUTPUT_TOP = 0;      // 
        public const int EEPROM_ADR_OUTPUT1 = 0;      // 
        public const int EEPROM_ADR_OUTPUT2 = 1;      // 
        public const int EEPROM_ADR_OUTPUT3 = 2;      // 
        public const int EEPROM_ADR_OUTPUT4 = 3;      // 
        public const int EEPROM_ADR_OUTPUT5 = 4;      // 
        public const int EEPROM_ADR_OUTPUT6 = 5;      // 
        public const int EEPROM_ADR_INPUT_TOP = 6;      // 
        public const int EEPROM_ADR_INPUT1 = 0;      // 

        public const int EEPROM_DATA_SIZE = 9;      // 
        public const int EEPROM_PARA_SIZE = 8;      // 
        public const int TYPE_INDEX = 0;      // 
        public const int NUM_INDEX = 1;      // 
        public const int INIT_DELAY_INDEX = 2;      // 
        public const int BRIGHTNESS_INDEX = 3;      // 
        public const int VALUE1_INDEX = 4;      // 
        public const int VALUE2_INDEX = 5;      // 
        public const int VALUE3_INDEX = 6;      // 
        public const int VALUE4_INDEX = 7;      // 
        public const int VALUE5_INDEX = 8;      // 

        public const byte OUTPUT_TYPE_NUM = 8;	// 出力タイプ 項目数
        public const byte OUTPUT_TYPE_MAX = 7;	// 出力タイプ 最大値
        public const byte OUTPUT_TYPE_NONE = 0;	// 未設定
        public const byte OUTPUT_TYPE_ON = 1;	// ON
        public const byte OUTPUT_TYPE_BLINK = 2;	// 点滅
        public const byte OUTPUT_TYPE_SLOW_BLINK = 3;	// 明滅
        public const byte OUTPUT_TYPE_CANDLE = 4;	// ゆらぎ
        public const byte OUTPUT_TYPE_FLUORESCENT_LAMP = 5;	// 蛍光灯
        public const byte OUTPUT_TYPE_MUZZLE_FLASH = 6;	// マズルフラッシュ
        public const byte OUTPUT_TYPE_ROTATIONG_LIGHT = 7;	// 回転灯

        public const byte INPUT_TYPE_NUM = 5;	// 入力タイプ 項目数
        public const byte INPUT_TYPE_MAX = 4;	// 入力タイプ 最大値
        public const byte INPUT_TYPE_NONE = 0;	// 設定なし
        public const byte INPUT_TYPE_ON = 1;	// ONのとき有効
        public const byte INPUT_TYPE_OFF = 2;	// OFFのとき有効
        public const byte INPUT_TYPE_TOGGLE_ON = 3;	// ONされるたびに設定がトグルされる
        public const byte INPUT_TYPE_TOGGLE_OFF = 4;	// OFFされるたびに設定がトグルされる

        public const int OUTPUT_TYPE_BLINK_CYCLE_MIN = 10;  // 点滅 周期 最小値[ms]
        public const int OUTPUT_TYPE_BLINK_CYCLE_MAX = 30000;  // 点滅 周期 最大値[ms]
        public const int OUTPUT_TYPE_BLINK_DUTY_MIN = 1;  // 明るさ 最小値
        public const int OUTPUT_TYPE_BLINK_DUTY_MAX = 20;  // 明るさ 最大値

        public const int SETTING_LIST_INDEX_NO = 1;
        public const int SETTING_LIST_INDEX_PATTERN = 2;
        public const int SETTING_LIST_INDEX_ASSIGN = 3;


        public const string OUTPUT_LOOP_SETTING_ONE_STR = "1回";	// 
        public const string OUTPUT_LOOP_SETTING_LOOP_STR = "繰り返し";	// 

        public const string OUTPUT_TYPE_PARA_LOOP_STR = "繰り返し";	// 
        public const string OUTPUT_TYPE_PARA_INIT_DELAY_STR = "初期遅延時間[s]";	// 
        public const string OUTPUT_TYPE_PARA_ON_TIME_STR = "ON時間[s]";	// 
        public const string OUTPUT_TYPE_PARA_OFF_TIME_STR = "OFF時間[s]";	// 
        public const string OUTPUT_TYPE_PARA_ONOFF_TIME_STR = "明減時間[s]";	// 
        public const string OUTPUT_TYPE_PARA_BRIGHTNESS_STR = "輝度";	// Duty
        public const string OUTPUT_TYPE_PARA_STRENGTH_STR = "強さ";	// 
        public const string OUTPUT_TYPE_PARA_SPEED_STR = "速さ";	// 
        public const string OUTPUT_TYPE_PARA_FREQUENCY_STR = "頻度";	// 
        public const string OUTPUT_TYPE_PARA_NUMBER_STR = "点射数";	// 
        public const string OUTPUT_TYPE_PARA_MUZZLE_FLASH_SPEED_STR = "点射速度[s]";	// 
        public const string OUTPUT_TYPE_PARA_MUZZLE_FLASH_INTERVAL_STR = "点射間隔[s]";	// 

        public const byte OUTPUT_TYPE_PARA_LOOP_DEFAULT = 0;
        public const byte OUTPUT_TYPE_PARA_INIT_DELAY_DEFAULT = 0;    // 0s
        public const byte OUTPUT_TYPE_PARA_BRIGHTNESS_DEFAULT = 20;    // 100%
        public const int OUTPUT_TYPE_PARA_ON_TIME_DEFAULT = 1000;       // 1000ms
        public const int OUTPUT_TYPE_PARA_OFF_TIME_DEFAULT = 1000;      // 1000ms
        public const int OUTPUT_TYPE_PARA_ONOFF_TIME_DEFAULT = 1000;       // 1000ms
        public const int OUTPUT_TYPE_PARA_STRENGTH_DEFAULT = 3;       // 3
        public const int OUTPUT_TYPE_PARA_SPEED_DEFAULT = 5;       // 3
        public const int OUTPUT_TYPE_PARA_FREQUENCY_DEFAULT = 3;       // 3
        public const int OUTPUT_TYPE_PARA_NUMBER_DEFAULT = 5;       // 5
        public const int OUTPUT_TYPE_PARA_MUZZLE_FLASH_SPEED_DEFAULT = 100;       // 100ms
        public const int OUTPUT_TYPE_PARA_MUZZLE_FLASH_INTERVAL_DEFAULT = 3000;       // 3000ms

        public const byte OUTPUT_TYPE_ROTATIONG_LIGHT_NUM = 3;	// 回転灯数

        public const int OUTPUT_PARA_TIME_DIV = 1000;   // / s->ms
        public const int OUTPUT_PARA_TIME_MUL = 1000;   // * ms->s

        public const int OUTPUT_PARA1_X = 115;
        public const int OUTPUT_PARA1_Y = 95;
        public const int OUTPUT_PARA2_X = 115;
        public const int OUTPUT_PARA2_Y = 120;
        public const int OUTPUT_PARA3_X = 115;
        public const int OUTPUT_PARA3_Y = 145;
        public const int OUTPUT_PARA4_X = 115;
        public const int OUTPUT_PARA4_Y = 170;
        public const int OUTPUT_PARA5_X = 115;
        public const int OUTPUT_PARA5_Y = 195;

        public const int SETTING_FILE_HEADER_SIZE = 16;
        public const int SETTING_FILE_MODEL_NAME_SIZE = 16;
        public const int SETTING_FILE_HEADER_TOTAL_SIZE_INDEX = 0;
        public const int SETTING_FILE_HEADER_FILE_VER_INDEX = 1;
        public const int SETTING_FILE_HEADER_HEADER_SIZE_INDEX = 2;
        public const int SETTING_FILE_HEADER_MODEL_NAME_SIZE_INDEX = 3;
        public const int SETTING_FILE_HEADER_INPUT_SIZE_INDEX = 4;
        public const int SETTING_FILE_HEADER_INPUT_NUM_INDEX = 5;
        public const int SETTING_FILE_HEADER_OUTPUT_SIZE_INDEX = 6;
        public const int SETTING_FILE_HEADER_OUTPUT_NUM_INDEX = 7;
    }

} //namespace LED_Controller_for_Models_CT