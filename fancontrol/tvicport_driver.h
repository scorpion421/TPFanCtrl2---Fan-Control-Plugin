// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  TVicPort Driver Implementation
//
// --------------------------------------------------------------

#ifndef TVICPORT_DRIVER_H
#define TVICPORT_DRIVER_H

#pragma once

#include "iec_driver.h"

class TVicPortDriver : public IECDriver {
private:
    bool m_isOpen = false;
    ECDriverStatus m_status = ECDriverStatus::NotInitialized;

public:
    TVicPortDriver();
    virtual ~TVicPortDriver();

    bool Open() override;
    void Close() override;
    bool IsOpen() const override;

    unsigned char ReadPort(unsigned short port) override;
    void WritePort(unsigned short port, unsigned char value) override;

    ECDriverType GetType() const override { return ECDriverType::TVicPort; }
    const char* GetName() const override { return "TVicPort (Kernel Port-I/O Driver)"; }
    ECDriverStatus GetStatus() const override { return m_status; }
    const char* GetStatusDescription() const override;
};

#endif // TVICPORT_DRIVER_H
