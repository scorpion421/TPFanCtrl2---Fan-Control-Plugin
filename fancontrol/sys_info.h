// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  System Info & ThinkPad Model Detection
//
// --------------------------------------------------------------

#ifndef SYS_INFO_H
#define SYS_INFO_H

#pragma once

#include <string>

class SysInfo {
public:
    static bool IsRunningAsAdmin();
    static bool IsMemoryIntegrityHVCIActive();
    static std::string GetThinkPadModel();
    static std::string GetBIOSVersion();
    static std::string GetWindowsVersionDescription();
};

#endif // SYS_INFO_H
