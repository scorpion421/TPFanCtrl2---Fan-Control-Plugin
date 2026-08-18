// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  Driver Manager
//
// --------------------------------------------------------------

#ifndef DRIVER_MANAGER_H
#define DRIVER_MANAGER_H

#pragma once

#include "iec_driver.h"
#include "tvicport_driver.h"
#include "mock_ec_driver.h"
#include <memory>

class DriverManager {
private:
    static std::unique_ptr<IECDriver> s_activeDriver;
    static bool s_mockAllowed;

public:
    static bool Initialize(bool allowMockFallback = true);
    static void Shutdown();
    static IECDriver* GetActiveDriver();
    static bool IsDriverActive();
    static ECDriverType GetActiveDriverType();
    static const char* GetActiveDriverName();
    static const char* GetActiveDriverStatus();
};

#endif // DRIVER_MANAGER_H
