#pragma once

#include <windows.h>
#include <tchar.h>

class CDynamicIcon {
public:
	CDynamicIcon(const char line1[3], const char line2[3], const int iFarbeIconA);
	~CDynamicIcon();

	HICON GetHIcon();

private:
	HDC memDC1_ = NULL;
	HDC memDC2_ = NULL;
	HBITMAP oldBmp_1 = NULL;
	HBITMAP oldBmp_2 = NULL;
	HBITMAP iconBmp_ = NULL;
	HBITMAP iconMaskBmp_ = NULL;
	HICON icon_ = NULL;
	int iconWidth_ = 16;
	int iconHeight_ = 16;

	HFONT CreateDynamicFont(HDC hDC, int height);

	CDynamicIcon() = delete;
	CDynamicIcon(const CDynamicIcon&) = delete;
	CDynamicIcon& operator=(const CDynamicIcon&) = delete;
};
