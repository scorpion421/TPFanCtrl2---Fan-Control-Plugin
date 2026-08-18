// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  Hardware Access Layer: IECDriver Interface
//
// --------------------------------------------------------------

#ifndef IEC_DRIVER_H
#define IEC_DRIVER_H

#pragma once

enum class ECDriverType {
    None,
    TVicPort,
    WinRing0,
    Mock,
    AcpiWmi
};

enum class ECDriverStatus {
    NotInitialized,
    Success,
    DriverNotFound,
    AccessDenied,
    BlockedByHVCI,
    DeviceNotSupported,
    MockMode
};

class IECDriver {
public:
    virtual ~IECDriver() = default;

    // Driver Lifecycle
    virtual bool Open() = 0;
    virtual void Close() = 0;
    virtual bool IsOpen() const = 0;

    // Port I/O Operations
    virtual unsigned char ReadPort(unsigned short port) = 0;
    virtual void WritePort(unsigned short port, unsigned char value) = 0;

    // Driver Metadata & Status
    virtual ECDriverType GetType() const = 0;
    virtual const char* GetName() const = 0;
    virtual ECDriverStatus GetStatus() const = 0;
    virtual const char* GetStatusDescription() const = 0;
};

#endif // IEC_DRIVER_H
