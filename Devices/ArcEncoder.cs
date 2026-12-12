// ARC Monitor (VID 0x5131 / PID 0x2007, TM1721 segment display) protokolünün taşınmış hali.
// Kaynak: kurulu "ARC Monitor.exe" dosyasından birlikte-çalışabilirlik için çıkarıldı;
// segment tabloları ve çerçeve düzeni aynen korunmuştur.
#pragma warning disable
using System;

namespace SevilenMonitor.Devices;

/// <summary>ClsMain'in ekranla ilgili alanları (ARC'deki statik durumun karşılığı).</summary>
public sealed class ArcState
{
    public int CPUTempC, CPUTempF, CPUUtili, GPUTempC, GPUTempF, GPUUtili;
    public int NowShowMode;   // 0=°C, 1=°F, 2=kullanım
    public int ShowMode;
}

public sealed class ArcEncoder
{
    private readonly ArcState ClsMain = new ArcState();
    public ArcState State => ClsMain;

    private int[] ValueArray = new int[20];
    private int[] lcd_buf = new int[16];
    private int error_shandeng;
    private byte sendi;
	private int[] kedu60duan = new int[60]
	{
		4, 4, 4, 4, 4, 4, 4, 4, 3, 3,
		3, 3, 3, 3, 3, 3, 2, 2, 2, 2,
		2, 2, 2, 2, 1, 1, 1, 1, 1, 1,
		1, 1, 0, 0, 0, 0, 0, 0, 0, 0,
		10, 9, 9, 8, 8, 7, 7, 6, 6, 6,
		6, 6, 5, 5, 5, 5, 5, 5, 5, 5
	};

	private byte[] kedu60wei = new byte[60]
	{
		16, 32, 64, 128, 8, 4, 2, 1, 16, 32,
		64, 128, 8, 4, 2, 1, 16, 32, 64, 128,
		8, 4, 2, 1, 16, 32, 64, 128, 8, 4,
		2, 1, 16, 32, 64, 128, 8, 4, 2, 1,
		8, 128, 8, 128, 8, 128, 8, 128, 8, 4,
		2, 1, 16, 32, 64, 128, 8, 4, 2, 1
	};

    /// <summary>64 baytlık yük üretir. HID raporu: [reportId] + bu 64 bayt.</summary>
    public byte[] BuildFrame()
    {
        byte[] frame = null;
        SendData2(ValueArray, f => frame = f);
        return frame;
    }

	private void SendData2(int[] ValueArray, Action<byte[]> sink)
	{
		try
		{
			byte[] array = new byte[64];
			array[0] = sendi++;
			int num = 4;
			array[num++] = 0;
			array[num++] = (byte)(ValueArray[0] / 100 % 10);
			array[num++] = (byte)(ValueArray[0] / 10 % 10);
			array[num++] = (byte)(ValueArray[0] % 10);
			array[num++] = 0;
			array[num++] = (byte)(ValueArray[1] / 100 % 10);
			array[num++] = (byte)(ValueArray[1] / 10 % 10);
			array[num++] = (byte)(ValueArray[1] % 10);
			array[num++] = 0;
			array[num++] = (byte)(ValueArray[2] / 100 % 10);
			array[num++] = (byte)(ValueArray[2] / 10 % 10);
			array[num++] = (byte)(ValueArray[2] % 10);
			array[num++] = (byte)(ValueArray[3] / 1000 % 10);
			array[num++] = (byte)(ValueArray[3] / 100 % 10);
			array[num++] = (byte)(ValueArray[3] / 10 % 10);
			array[num++] = (byte)(ValueArray[3] % 10);
			array[2] = 2;
			num = 24;
			array[num++] = (byte)(ValueArray[3] / 1000 % 10);
			array[num++] = (byte)(ValueArray[3] / 100 % 10);
			array[num++] = (byte)(ValueArray[3] / 10 % 10);
			array[num++] = (byte)(ValueArray[3] % 10);
			if (array[24] == 0)
			{
				array[24] = 10;
				if (array[25] == 0)
				{
					array[25] = 10;
					if (array[26] == 0)
					{
						array[26] = 10;
					}
				}
			}
			array[num++] = 0;
			array[num++] = (byte)(ValueArray[2] / 100 % 10);
			array[num++] = (byte)(ValueArray[2] / 10 % 10);
			array[num++] = (byte)(ValueArray[2] % 10);
			if (array[29] == 0 && array[30] == 0)
			{
				array[30] = 10;
			}
			array[num++] = 0;
			array[num++] = (byte)(ValueArray[1] / 100 % 10);
			array[num++] = (byte)(ValueArray[1] / 10 % 10);
			array[num++] = (byte)(ValueArray[1] % 10);
			if (array[33] == 0 && array[34] == 0)
			{
				array[34] = 10;
			}
			array[num++] = 1;
			array[num++] = (byte)(ValueArray[0] / 100 % 10);
			array[num++] = (byte)(ValueArray[0] / 10 % 10);
			array[num++] = (byte)(ValueArray[0] % 10);
			if (array[37] == 0)
			{
				array[37] = 10;
				_ = array[38];
			}
			if (ValueArray[0] >= 1000)
			{
				error_shandeng++;
				if (error_shandeng % 2 == 0)
				{
					array[37] = (array[38] = 14);
					array[39] = 10;
				}
				else
				{
					array[37] = (byte)(ValueArray[0] / 1000 % 10);
					array[38] = (byte)(ValueArray[0] / 100 % 10);
					array[39] = (byte)(ValueArray[0] / 10 % 10);
				}
				array[36] = 0;
			}
			TM1721_show1(array);
			for (num = 0; num < 16; num++)
			{
				array[24 + num] = (byte)lcd_buf[num];
			}
			TM1721_show4(array);
			for (num = 0; num < 16; num++)
			{
				array[40 + num] = (byte)lcd_buf[num];
			}
			sink(array);
		}
		catch (Exception ex)
		{
			;
		}
	}

	private void smg_tab3(int index, byte value)
	{
		lcd_buf[index] |= value;
	}

	private void smgl3(int num)
	{
		switch (num % 10)
		{
		case 1:
			smg_tab3(2, 1);
			smg_tab3(12, 1);
			break;
		case 2:
			smg_tab3(0, 1);
			smg_tab3(2, 1);
			smg_tab3(6, 1);
			smg_tab3(8, 1);
			smg_tab3(10, 1);
			break;
		case 3:
			smg_tab3(0, 1);
			smg_tab3(2, 1);
			smg_tab3(6, 1);
			smg_tab3(12, 1);
			smg_tab3(10, 1);
			break;
		case 4:
			smg_tab3(2, 1);
			smg_tab3(12, 1);
			smg_tab3(4, 1);
			smg_tab3(6, 1);
			break;
		case 5:
			smg_tab3(0, 1);
			smg_tab3(12, 1);
			smg_tab3(10, 1);
			smg_tab3(4, 1);
			smg_tab3(6, 1);
			break;
		case 6:
			smg_tab3(0, 1);
			smg_tab3(12, 1);
			smg_tab3(10, 1);
			smg_tab3(8, 1);
			smg_tab3(4, 1);
			smg_tab3(6, 1);
			break;
		case 7:
			smg_tab3(0, 1);
			smg_tab3(2, 1);
			smg_tab3(12, 1);
			break;
		case 8:
			smg_tab3(0, 1);
			smg_tab3(2, 1);
			smg_tab3(12, 1);
			smg_tab3(10, 1);
			smg_tab3(8, 1);
			smg_tab3(4, 1);
			smg_tab3(6, 1);
			break;
		case 9:
			smg_tab3(0, 1);
			smg_tab3(2, 1);
			smg_tab3(12, 1);
			smg_tab3(10, 1);
			smg_tab3(4, 1);
			smg_tab3(6, 1);
			break;
		case 0:
			smg_tab3(0, 1);
			smg_tab3(2, 1);
			smg_tab3(12, 1);
			smg_tab3(10, 1);
			smg_tab3(8, 1);
			smg_tab3(4, 1);
			break;
		}
	}

	private void smgl2(int num)
	{
		switch (num % 10)
		{
		case 1:
			smg_tab3(4, 2);
			smg_tab3(2, 2);
			break;
		case 2:
			smg_tab3(12, 2);
			smg_tab3(4, 2);
			smg_tab3(8, 2);
			smg_tab3(0, 2);
			smg_tab3(6, 2);
			break;
		case 3:
			smg_tab3(12, 2);
			smg_tab3(4, 2);
			smg_tab3(8, 2);
			smg_tab3(2, 2);
			smg_tab3(6, 2);
			break;
		case 4:
			smg_tab3(4, 2);
			smg_tab3(2, 2);
			smg_tab3(10, 2);
			smg_tab3(8, 2);
			break;
		case 5:
			smg_tab3(12, 2);
			smg_tab3(2, 2);
			smg_tab3(6, 2);
			smg_tab3(10, 2);
			smg_tab3(8, 2);
			break;
		case 6:
			smg_tab3(12, 2);
			smg_tab3(2, 2);
			smg_tab3(6, 2);
			smg_tab3(0, 2);
			smg_tab3(10, 2);
			smg_tab3(8, 2);
			break;
		case 7:
			smg_tab3(12, 2);
			smg_tab3(4, 2);
			smg_tab3(2, 2);
			break;
		case 8:
			smg_tab3(12, 2);
			smg_tab3(4, 2);
			smg_tab3(2, 2);
			smg_tab3(6, 2);
			smg_tab3(0, 2);
			smg_tab3(10, 2);
			smg_tab3(8, 2);
			break;
		case 9:
			smg_tab3(12, 2);
			smg_tab3(4, 2);
			smg_tab3(2, 2);
			smg_tab3(6, 2);
			smg_tab3(10, 2);
			smg_tab3(8, 2);
			break;
		case 0:
			smg_tab3(12, 2);
			smg_tab3(4, 2);
			smg_tab3(2, 2);
			smg_tab3(6, 2);
			smg_tab3(0, 2);
			smg_tab3(10, 2);
			break;
		}
	}

	private void smgl1(int num)
	{
		switch (num % 10)
		{
		case 1:
			smg_tab3(10, 4);
			smg_tab3(4, 4);
			break;
		case 2:
			smg_tab3(2, 4);
			smg_tab3(10, 4);
			smg_tab3(6, 4);
			smg_tab3(8, 4);
			smg_tab3(12, 4);
			break;
		case 3:
			smg_tab3(2, 4);
			smg_tab3(10, 4);
			smg_tab3(6, 4);
			smg_tab3(4, 4);
			smg_tab3(12, 4);
			break;
		case 4:
			smg_tab3(10, 4);
			smg_tab3(4, 4);
			smg_tab3(0, 4);
			smg_tab3(6, 4);
			break;
		case 5:
			smg_tab3(2, 4);
			smg_tab3(4, 4);
			smg_tab3(12, 4);
			smg_tab3(0, 4);
			smg_tab3(6, 4);
			break;
		case 6:
			smg_tab3(2, 4);
			smg_tab3(4, 4);
			smg_tab3(12, 4);
			smg_tab3(8, 4);
			smg_tab3(0, 4);
			smg_tab3(6, 4);
			break;
		case 7:
			smg_tab3(2, 4);
			smg_tab3(10, 4);
			smg_tab3(4, 4);
			break;
		case 8:
			smg_tab3(2, 4);
			smg_tab3(10, 4);
			smg_tab3(4, 4);
			smg_tab3(12, 4);
			smg_tab3(8, 4);
			smg_tab3(0, 4);
			smg_tab3(6, 4);
			break;
		case 9:
			smg_tab3(2, 4);
			smg_tab3(10, 4);
			smg_tab3(4, 4);
			smg_tab3(12, 4);
			smg_tab3(0, 4);
			smg_tab3(6, 4);
			break;
		case 0:
			smg_tab3(2, 4);
			smg_tab3(10, 4);
			smg_tab3(4, 4);
			smg_tab3(12, 4);
			smg_tab3(8, 4);
			smg_tab3(0, 4);
			break;
		}
	}

	private void smgr3(int num)
	{
		switch (num % 10)
		{
		case 1:
			smg_tab3(0, 8);
			smg_tab3(6, 8);
			break;
		case 2:
			smg_tab3(10, 8);
			smg_tab3(0, 8);
			smg_tab3(2, 8);
			smg_tab3(4, 8);
			smg_tab3(8, 8);
			break;
		case 3:
			smg_tab3(10, 8);
			smg_tab3(0, 8);
			smg_tab3(2, 8);
			smg_tab3(6, 8);
			smg_tab3(8, 8);
			break;
		case 4:
			smg_tab3(0, 8);
			smg_tab3(6, 8);
			smg_tab3(12, 8);
			smg_tab3(2, 8);
			break;
		case 5:
			smg_tab3(10, 8);
			smg_tab3(6, 8);
			smg_tab3(8, 8);
			smg_tab3(12, 8);
			smg_tab3(2, 8);
			break;
		case 6:
			smg_tab3(10, 8);
			smg_tab3(6, 8);
			smg_tab3(8, 8);
			smg_tab3(4, 8);
			smg_tab3(12, 8);
			smg_tab3(2, 8);
			break;
		case 7:
			smg_tab3(10, 8);
			smg_tab3(0, 8);
			smg_tab3(6, 8);
			break;
		case 8:
			smg_tab3(10, 8);
			smg_tab3(0, 8);
			smg_tab3(6, 8);
			smg_tab3(8, 8);
			smg_tab3(4, 8);
			smg_tab3(12, 8);
			smg_tab3(2, 8);
			break;
		case 9:
			smg_tab3(10, 8);
			smg_tab3(0, 8);
			smg_tab3(6, 8);
			smg_tab3(8, 8);
			smg_tab3(12, 8);
			smg_tab3(2, 8);
			break;
		case 0:
			smg_tab3(10, 8);
			smg_tab3(0, 8);
			smg_tab3(6, 8);
			smg_tab3(8, 8);
			smg_tab3(4, 8);
			smg_tab3(12, 8);
			break;
		}
	}

	private void smgr2(int num)
	{
		switch (num % 10)
		{
		case 1:
			smg_tab3(2, 16);
			smg_tab3(12, 16);
			break;
		case 2:
			smg_tab3(4, 16);
			smg_tab3(2, 16);
			smg_tab3(6, 16);
			smg_tab3(10, 16);
			smg_tab3(8, 16);
			break;
		case 3:
			smg_tab3(4, 16);
			smg_tab3(2, 16);
			smg_tab3(6, 16);
			smg_tab3(12, 16);
			smg_tab3(8, 16);
			break;
		case 4:
			smg_tab3(2, 16);
			smg_tab3(12, 16);
			smg_tab3(0, 16);
			smg_tab3(6, 16);
			break;
		case 5:
			smg_tab3(4, 16);
			smg_tab3(12, 16);
			smg_tab3(8, 16);
			smg_tab3(0, 16);
			smg_tab3(6, 16);
			break;
		case 6:
			smg_tab3(4, 16);
			smg_tab3(12, 16);
			smg_tab3(8, 16);
			smg_tab3(10, 16);
			smg_tab3(0, 16);
			smg_tab3(6, 16);
			break;
		case 7:
			smg_tab3(4, 16);
			smg_tab3(2, 16);
			smg_tab3(12, 16);
			break;
		case 8:
			smg_tab3(4, 16);
			smg_tab3(2, 16);
			smg_tab3(12, 16);
			smg_tab3(8, 16);
			smg_tab3(10, 16);
			smg_tab3(0, 16);
			smg_tab3(6, 16);
			break;
		case 9:
			smg_tab3(4, 16);
			smg_tab3(2, 16);
			smg_tab3(12, 16);
			smg_tab3(8, 16);
			smg_tab3(0, 16);
			smg_tab3(6, 16);
			break;
		case 0:
			smg_tab3(4, 16);
			smg_tab3(2, 16);
			smg_tab3(12, 16);
			smg_tab3(8, 16);
			smg_tab3(10, 16);
			smg_tab3(0, 16);
			break;
		}
	}

	private void smgr1(int num)
	{
		switch (num % 10)
		{
		case 1:
			smg_tab3(10, 32);
			smg_tab3(2, 32);
			break;
		case 2:
			smg_tab3(8, 32);
			smg_tab3(10, 32);
			smg_tab3(6, 32);
			smg_tab3(0, 32);
			smg_tab3(4, 32);
			break;
		case 3:
			smg_tab3(8, 32);
			smg_tab3(10, 32);
			smg_tab3(6, 32);
			smg_tab3(2, 32);
			smg_tab3(4, 32);
			break;
		case 4:
			smg_tab3(10, 32);
			smg_tab3(2, 32);
			smg_tab3(12, 32);
			smg_tab3(6, 32);
			break;
		case 5:
			smg_tab3(8, 32);
			smg_tab3(2, 32);
			smg_tab3(4, 32);
			smg_tab3(12, 32);
			smg_tab3(6, 32);
			break;
		case 6:
			smg_tab3(8, 32);
			smg_tab3(2, 32);
			smg_tab3(4, 32);
			smg_tab3(0, 32);
			smg_tab3(12, 32);
			smg_tab3(6, 32);
			break;
		case 7:
			smg_tab3(8, 32);
			smg_tab3(10, 32);
			smg_tab3(2, 32);
			break;
		case 8:
			smg_tab3(8, 32);
			smg_tab3(10, 32);
			smg_tab3(2, 32);
			smg_tab3(4, 32);
			smg_tab3(0, 32);
			smg_tab3(12, 32);
			smg_tab3(6, 32);
			break;
		case 9:
			smg_tab3(8, 32);
			smg_tab3(10, 32);
			smg_tab3(2, 32);
			smg_tab3(4, 32);
			smg_tab3(12, 32);
			smg_tab3(6, 32);
			break;
		case 0:
			smg_tab3(8, 32);
			smg_tab3(10, 32);
			smg_tab3(2, 32);
			smg_tab3(4, 32);
			smg_tab3(0, 32);
			smg_tab3(12, 32);
			break;
		}
	}

	private void TM1721_show4(byte[] buf)
	{
		byte b = 0;
		int num = 0;
		for (b = 0; b < 16; b++)
		{
			lcd_buf[b] = 0;
		}
		if (ClsMain.NowShowMode == 0)
		{
			smg_tab3(1, 4);
			num = ClsMain.CPUTempC;
			smg_tab3(5, 2);
		}
		else if (ClsMain.NowShowMode == 1)
		{
			smg_tab3(1, 4);
			num = ClsMain.CPUTempF;
			smg_tab3(3, 2);
		}
		else
		{
			smg_tab3(1, 4);
			smg_tab3(5, 4);
			smg_tab3(3, 4);
			num = ClsMain.CPUUtili;
			smg_tab3(1, 2);
		}
		if (num > 999)
		{
			num = 999;
		}
		if (num >= 100)
		{
			smgl3(num / 100 % 10);
		}
		if (num >= 10)
		{
			smgl2(num / 10 % 10);
		}
		if (num >= 0)
		{
			smgl1(num % 10);
		}
		if (ClsMain.ShowMode == 0)
		{
			num = ClsMain.CPUTempC;
		}
		if (ClsMain.NowShowMode != 2)
		{
			num = ClsMain.CPUTempC;
		}
		num = (int)Math.Ceiling((double)num / 10.0);
		if (num >= 1)
		{
			smg_tab3(6, 64);
		}
		if (num >= 2)
		{
			smg_tab3(8, 64);
		}
		if (num >= 3)
		{
			smg_tab3(10, 64);
		}
		if (num >= 4)
		{
			smg_tab3(12, 64);
		}
		if (num >= 5)
		{
			smg_tab3(1, 1);
		}
		if (num >= 6)
		{
			smg_tab3(5, 1);
		}
		if (num >= 7)
		{
			smg_tab3(3, 1);
		}
		if (num >= 8)
		{
			smg_tab3(2, 64);
		}
		if (num >= 9)
		{
			smg_tab3(4, 64);
		}
		if (num >= 10)
		{
			smg_tab3(0, 64);
		}
		if (ClsMain.NowShowMode == 0)
		{
			smg_tab3(11, 4);
			num = ClsMain.GPUTempC;
			smg_tab3(7, 2);
		}
		else if (ClsMain.NowShowMode == 1)
		{
			smg_tab3(11, 4);
			num = ClsMain.GPUTempF;
			smg_tab3(9, 2);
		}
		else
		{
			smg_tab3(11, 4);
			smg_tab3(9, 4);
			smg_tab3(7, 4);
			num = ClsMain.GPUUtili;
			smg_tab3(11, 2);
		}
		if (num > 999)
		{
			num = 999;
		}
		if (num >= 100)
		{
			smgr3(num / 100 % 10);
		}
		if (num >= 10)
		{
			smgr2(num / 10 % 10);
		}
		if (num >= 0)
		{
			smgr1(num % 10);
		}
		if (ClsMain.ShowMode == 0)
		{
			num = ClsMain.GPUTempC;
		}
		if (ClsMain.NowShowMode != 2)
		{
			num = ClsMain.GPUTempC;
		}
		num = (int)Math.Ceiling((double)num / 10.0);
		if (num >= 1)
		{
			smg_tab3(9, 1);
		}
		if (num >= 2)
		{
			smg_tab3(11, 1);
		}
		if (num >= 3)
		{
			smg_tab3(0, 128);
		}
		if (num >= 4)
		{
			smg_tab3(2, 128);
		}
		if (num >= 5)
		{
			smg_tab3(4, 128);
		}
		if (num >= 6)
		{
			smg_tab3(7, 1);
		}
		if (num >= 7)
		{
			smg_tab3(12, 128);
		}
		if (num >= 8)
		{
			smg_tab3(10, 128);
		}
		if (num >= 9)
		{
			smg_tab3(8, 128);
		}
		if (num >= 10)
		{
			smg_tab3(6, 128);
		}
	}

	private void smg88_tab1(int index, byte value)
	{
		lcd_buf[index] |= value;
	}

	private void smg88l(int num)
	{
		switch (num % 10)
		{
		case 1:
			smg88_tab1(8, 2);
			smg88_tab1(9, 32);
			break;
		case 2:
			smg88_tab1(8, 32);
			smg88_tab1(8, 2);
			smg88_tab1(8, 16);
			smg88_tab1(9, 1);
			smg88_tab1(9, 16);
			break;
		case 3:
			smg88_tab1(8, 32);
			smg88_tab1(8, 2);
			smg88_tab1(8, 16);
			smg88_tab1(9, 32);
			smg88_tab1(9, 16);
			break;
		case 4:
			smg88_tab1(8, 2);
			smg88_tab1(9, 32);
			smg88_tab1(9, 2);
			smg88_tab1(8, 16);
			break;
		case 5:
			smg88_tab1(8, 32);
			smg88_tab1(9, 32);
			smg88_tab1(9, 16);
			smg88_tab1(9, 2);
			smg88_tab1(8, 16);
			break;
		case 6:
			smg88_tab1(8, 32);
			smg88_tab1(9, 32);
			smg88_tab1(9, 16);
			smg88_tab1(9, 1);
			smg88_tab1(9, 2);
			smg88_tab1(8, 16);
			break;
		case 7:
			smg88_tab1(8, 32);
			smg88_tab1(8, 2);
			smg88_tab1(9, 32);
			break;
		case 8:
			smg88_tab1(8, 32);
			smg88_tab1(8, 2);
			smg88_tab1(9, 32);
			smg88_tab1(9, 16);
			smg88_tab1(9, 1);
			smg88_tab1(9, 2);
			smg88_tab1(8, 16);
			break;
		case 9:
			smg88_tab1(8, 32);
			smg88_tab1(8, 2);
			smg88_tab1(9, 32);
			smg88_tab1(9, 16);
			smg88_tab1(9, 2);
			smg88_tab1(8, 16);
			break;
		case 0:
			smg88_tab1(8, 32);
			smg88_tab1(8, 2);
			smg88_tab1(9, 32);
			smg88_tab1(9, 16);
			smg88_tab1(9, 1);
			smg88_tab1(9, 2);
			break;
		}
	}

	private void smg88r(int num)
	{
		switch (num % 10)
		{
		case 1:
			smg88_tab1(7, 2);
			smg88_tab1(10, 2);
			break;
		case 2:
			smg88_tab1(7, 32);
			smg88_tab1(7, 2);
			smg88_tab1(7, 1);
			smg88_tab1(8, 1);
			smg88_tab1(10, 1);
			break;
		case 3:
			smg88_tab1(7, 32);
			smg88_tab1(7, 2);
			smg88_tab1(7, 1);
			smg88_tab1(10, 2);
			smg88_tab1(10, 1);
			break;
		case 4:
			smg88_tab1(7, 2);
			smg88_tab1(10, 2);
			smg88_tab1(7, 16);
			smg88_tab1(7, 1);
			break;
		case 5:
			smg88_tab1(7, 32);
			smg88_tab1(10, 2);
			smg88_tab1(10, 1);
			smg88_tab1(7, 16);
			smg88_tab1(7, 1);
			break;
		case 6:
			smg88_tab1(7, 32);
			smg88_tab1(10, 2);
			smg88_tab1(10, 1);
			smg88_tab1(8, 1);
			smg88_tab1(7, 16);
			smg88_tab1(7, 1);
			break;
		case 7:
			smg88_tab1(7, 32);
			smg88_tab1(7, 2);
			smg88_tab1(10, 2);
			break;
		case 8:
			smg88_tab1(7, 32);
			smg88_tab1(7, 2);
			smg88_tab1(10, 2);
			smg88_tab1(10, 1);
			smg88_tab1(8, 1);
			smg88_tab1(7, 16);
			smg88_tab1(7, 1);
			break;
		case 9:
			smg88_tab1(7, 32);
			smg88_tab1(7, 2);
			smg88_tab1(10, 2);
			smg88_tab1(10, 1);
			smg88_tab1(7, 16);
			smg88_tab1(7, 1);
			break;
		case 0:
			smg88_tab1(7, 32);
			smg88_tab1(7, 2);
			smg88_tab1(10, 2);
			smg88_tab1(10, 1);
			smg88_tab1(8, 1);
			smg88_tab1(7, 16);
			break;
		}
	}

	private void smg88_60(int num)
	{
		num = num * 60 / 100;
		if (num > 60)
		{
			num = 60;
		}
		for (int i = 0; i < num; i++)
		{
			smg88_tab1(kedu60duan[i], kedu60wei[i]);
		}
	}

	private byte tran_num(byte num)
	{
		int num2 = TM1721_CHAR(num);
		return (byte)(((uint)(num2 >> 4) & 0xFu) | ((uint)(num2 << 4) & 0xF0u));
	}

	private void TM1721_show1(byte[] buf)
	{
		byte b = 0;
		for (b = 0; b < 16; b++)
		{
			lcd_buf[b] = 0;
		}
		lcd_buf[0] = tran_num(buf[27]);
		lcd_buf[1] = tran_num(buf[26]);
		lcd_buf[2] = tran_num(buf[25]);
		lcd_buf[3] = tran_num(buf[24]);
		lcd_buf[4] = tran_num(buf[31]);
		lcd_buf[5] = tran_num(buf[30]);
		if (buf[29] != 0)
		{
			lcd_buf[6] = 2;
		}
		lcd_buf[6] |= TM1721_CHAR(buf[35]) & 0xF0;
		lcd_buf[7] |= TM1721_CHAR(buf[35]) & 0xF;
		lcd_buf[6] |= TM1721_CHAR(buf[35]) & 0xF0;
		lcd_buf[7] |= TM1721_CHAR(buf[35]) & 0xF;
		lcd_buf[7] |= (tran_num(buf[34]) << 4) & 0xF0;
		lcd_buf[8] |= (tran_num(buf[34]) >> 4) & 0xF;
		if (buf[33] != 0)
		{
			lcd_buf[7] |= 128;
		}
		else
		{
			lcd_buf[7] &= -129;
		}
		lcd_buf[8] |= TM1721_CHAR(buf[39]) & 0xF0;
		lcd_buf[9] |= TM1721_CHAR(buf[39]) & 0xF;
		lcd_buf[9] |= TM1721_CHAR(buf[38]) & 0xF0;
		lcd_buf[10] |= TM1721_CHAR(buf[38]) & 0xF;
		lcd_buf[10] |= TM1721_CHAR(buf[37]) & 0xF0;
		lcd_buf[11] |= TM1721_CHAR(buf[37]) & 0xF;
		if (buf[36] != 0)
		{
			lcd_buf[9] |= 128;
		}
		fuhao_in_buf();
	}

	private void fuhao_in_buf()
	{
		lcd_buf[0] |= 8;
		lcd_buf[1] |= 8;
		lcd_buf[3] |= 8;
		lcd_buf[4] |= 8;
		lcd_buf[6] |= 141;
		lcd_buf[8] |= 128;
		lcd_buf[10] |= 128;
	}

	private int TM1721_CHAR(byte cha)
	{
		byte result = 0;
		switch (cha)
		{
		case 0:
			result = 95;
			break;
		case 1:
			result = 80;
			break;
		case 2:
			result = 61;
			break;
		case 3:
			result = 121;
			break;
		case 4:
			result = 114;
			break;
		case 5:
			result = 107;
			break;
		case 6:
			result = 111;
			break;
		case 7:
			result = 81;
			break;
		case 8:
			result = 127;
			break;
		case 9:
			result = 123;
			break;
		case 10:
			result = 128;
			break;
		case 11:
			result = 0;
			break;
		case 14:
			result = 47;
			break;
		}
		return result;
	}

}
