#include "_prec.h"
#include "DynamicIcon.h"
#include <string.h>

CDynamicIcon::CDynamicIcon(const char line1[3], const char line2[3], const int iFarbeIconA) {
    char _line1[8] = { 0 };
    char _line2[8] = { 0 };
    if (line1) strncpy_s(_line1, sizeof(_line1), line1, 3);
    if (line2) strncpy_s(_line2, sizeof(_line2), line2, 3);

    iconWidth_ = GetSystemMetrics(SM_CXSMICON);
    iconHeight_ = GetSystemMetrics(SM_CYSMICON);
    if (iconWidth_ <= 0) iconWidth_ = 16;
    if (iconHeight_ <= 0) iconHeight_ = 16;

    HDC hDC = GetDC(0);
    memDC1_ = CreateCompatibleDC(hDC);
    memDC2_ = CreateCompatibleDC(hDC);
    iconBmp_ = CreateCompatibleBitmap(hDC, iconWidth_, iconHeight_);
    iconMaskBmp_ = CreateCompatibleBitmap(hDC, iconWidth_, iconHeight_);

    oldBmp_1 = (HBITMAP)SelectObject(memDC1_, iconBmp_);
    oldBmp_2 = (HBITMAP)SelectObject(memDC2_, iconMaskBmp_);

    HBRUSH hWhiteBrush = CreateSolidBrush(RGB(255, 255, 255));
    HBRUSH hOldBrush2 = (HBRUSH)SelectObject(memDC2_, hWhiteBrush);
    PatBlt(memDC2_, 0, 0, iconWidth_, iconHeight_, PATCOPY);
    SelectObject(memDC2_, hOldBrush2);
    DeleteObject(hWhiteBrush);

    COLORREF bgColor;
    switch (iFarbeIconA) {
    case 10: bgColor = RGB(240, 240, 240); break;
    case 11: bgColor = RGB(191, 239, 255); break;
    case 12: bgColor = RGB(255, 235, 59);  break;
    case 13: bgColor = RGB(255, 152, 0);   break;
    case 14: bgColor = RGB(244, 67, 54);   break;
    case 21: bgColor = RGB(200, 255, 200); break;
    case 22: bgColor = RGB(165, 235, 165); break;
    case 23: bgColor = RGB(76, 175, 80);   break;
    case 24: bgColor = RGB(56, 142, 60);   break;
    case 25: bgColor = RGB(27, 94, 32);    break;
    default: bgColor = RGB(255, 255, 255); break;
    }

    HRGN rgnColor = CreateRoundRectRgn(0, 0, iconWidth_ + 1, iconHeight_ + 1, (iconWidth_ / 4), (iconHeight_ / 4));
    HBRUSH hBgBrush = CreateSolidBrush(bgColor);
    FillRgn(memDC1_, rgnColor, hBgBrush);
    DeleteObject(hBgBrush);

    HBRUSH hBlackBrush = CreateSolidBrush(RGB(0, 0, 0));
    FillRgn(memDC2_, rgnColor, hBlackBrush);
    DeleteObject(hBlackBrush);
    DeleteObject(rgnColor);

    HFONT hfnt = CreateDynamicFont(memDC1_, iconHeight_);
    HFONT hOldFont = (HFONT)SelectObject(memDC1_, hfnt);
    SetBkMode(memDC1_, TRANSPARENT);
    SetTextColor(memDC1_, (iFarbeIconA == 14 || iFarbeIconA == 24 || iFarbeIconA == 25) ? RGB(255, 255, 255) : RGB(10, 10, 10));

    RECT r1;
    r1.left = 0;
    r1.right = iconWidth_;
    r1.top = 0;
    r1.bottom = iconHeight_ / 2 + 1;
    DrawTextA(memDC1_, _line1, (int)strlen(_line1), &r1, DT_CENTER | DT_VCENTER | DT_SINGLELINE);

    RECT r2;
    r2.left = 0;
    r2.right = iconWidth_;
    r2.top = iconHeight_ / 2;
    r2.bottom = iconHeight_;
    DrawTextA(memDC1_, _line2, (int)strlen(_line2), &r2, DT_CENTER | DT_VCENTER | DT_SINGLELINE);

    SelectObject(memDC1_, hOldFont);
    DeleteObject(hfnt);

    SelectObject(memDC1_, oldBmp_1);
    DeleteDC(memDC1_);
    memDC1_ = NULL;

    SelectObject(memDC2_, oldBmp_2);
    DeleteDC(memDC2_);
    memDC2_ = NULL;

    ReleaseDC(0, hDC);

    ICONINFO ii = { TRUE, 0, 0, iconMaskBmp_, iconBmp_ };
    icon_ = CreateIconIndirect(&ii);
}

CDynamicIcon::~CDynamicIcon() {
    if (icon_) DestroyIcon(icon_);
    if (iconBmp_) DeleteObject(iconBmp_);
    if (iconMaskBmp_) DeleteObject(iconMaskBmp_);
    if (memDC1_) DeleteDC(memDC1_);
    if (memDC2_) DeleteDC(memDC2_);
}

HICON CDynamicIcon::GetHIcon() {
    return icon_;
}

HFONT CDynamicIcon::CreateDynamicFont(HDC hDC, int height) {
    LOGFONTA lf;
    SecureZeroMemory(&lf, sizeof(LOGFONTA));

    int baseFontHeight = (height * 38) / 100;
    if (baseFontHeight < 7) baseFontHeight = 7;

    lf.lfHeight = -baseFontHeight;
    lf.lfWeight = FW_BOLD;
    lf.lfQuality = CLEARTYPE_QUALITY;
    lf.lfPitchAndFamily = DEFAULT_PITCH | FF_SWISS;
    strcpy_s(lf.lfFaceName, sizeof(lf.lfFaceName), "Segoe UI");

    HFONT hf = CreateFontIndirectA(&lf);
    if (!hf) {
        strcpy_s(lf.lfFaceName, sizeof(lf.lfFaceName), "Tahoma");
        hf = CreateFontIndirectA(&lf);
    }
    return hf;
}
