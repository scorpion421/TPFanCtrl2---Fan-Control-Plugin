#include "_prec.h"
#include "DynamicIcon.h"
#include <string.h>

CDynamicIcon::CDynamicIcon(const char* line1, const char* line2, const int iFarbeIconA, const int iFontIconA) {
    char _line1[8] = { 0 };
    char _line2[8] = { 0 };
    if (line1) strncpy_s(_line1, sizeof(_line1), line1, 4);
    if (line2) strncpy_s(_line2, sizeof(_line2), line2, 4);

    // Get system metrics for small icon (DPI aware: 16, 20, 24, 32, etc.)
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

    // Prepare mask: fill white (transparent in mask)
    HBRUSH hWhiteBrush = CreateSolidBrush(RGB(255, 255, 255));
    HBRUSH hOldBrush2 = (HBRUSH)SelectObject(memDC2_, hWhiteBrush);
    PatBlt(memDC2_, 0, 0, iconWidth_, iconHeight_, PATCOPY);
    SelectObject(memDC2_, hOldBrush2);
    DeleteObject(hWhiteBrush);

    // Background color selection for color icon
    COLORREF bgColor;
    switch (iFarbeIconA) {
    case 10: bgColor = RGB(240, 240, 240); break; // Grey
    case 11: bgColor = RGB(191, 239, 255); break; // Blue
    case 12: bgColor = RGB(255, 235, 59);  break; // Yellow
    case 13: bgColor = RGB(255, 152, 0);   break; // Orange
    case 14: bgColor = RGB(244, 67, 54);   break; // Red
    case 21: bgColor = RGB(200, 255, 200); break; // Very light green
    case 22: bgColor = RGB(165, 235, 165); break; // Light green
    case 23: bgColor = RGB(76, 175, 80);   break; // Green
    case 24: bgColor = RGB(56, 142, 60);   break; // Dark green
    case 25: bgColor = RGB(27, 94, 32);    break; // Very dark green
    default: bgColor = RGB(255, 255, 255); break; // White
    }

    HRGN rgnColor = CreateRoundRectRgn(0, 0, iconWidth_ + 1, iconHeight_ + 1, (iconWidth_ / 4), (iconHeight_ / 4));
    HBRUSH hBgBrush = CreateSolidBrush(bgColor);
    FillRgn(memDC1_, rgnColor, hBgBrush);
    DeleteObject(hBgBrush);

    // Mask shape (black means opaque)
    HBRUSH hBlackBrush = CreateSolidBrush(RGB(0, 0, 0));
    FillRgn(memDC2_, rgnColor, hBlackBrush);
    DeleteObject(hBlackBrush);
    DeleteObject(rgnColor);

    // Draw lines of text
    HFONT hfnt = CreateDynamicFont(memDC1_, iconHeight_, iFontIconA);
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

HFONT CDynamicIcon::CreateDynamicFont(HDC hDC, int height, int customFontSize) {
    LOGFONTA lf;
    SecureZeroMemory(&lf, sizeof(LOGFONTA));

    int baseFontHeight = (height * 38) / 100;
    if (customFontSize > 0) {
        baseFontHeight = (height * (customFontSize + 28)) / 100;
    }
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
