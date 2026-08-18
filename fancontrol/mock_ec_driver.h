// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  Mock EC Driver (Simulation & Test Fallback)
//
// --------------------------------------------------------------

#ifndef MOCK_EC_DRIVER_H
#define MOCK_EC_DRIVER_H

#pragma once

#include "iec_driver.h"
#include <array>

class MockECDriver : public IECDriver {
private:
    bool m_isOpen = false;
    std::array<unsigned char, 256> m_ecMemory;
    unsigned char m_lastCommand = 0;
    int m_stateStep = 0;
    int m_targetOffset = 0;
    unsigned short m_activeFanSwitch = 0;

    void ResetECState();
    void SimulateThermalDynamics();

public:
    MockECDriver();
    virtual ~MockECDriver();

    bool Open() override;
    void Close() override;
    bool IsOpen() const override;

    unsigned char ReadPort(unsigned short port) override;
    void WritePort(unsigned short port, unsigned char value) override;

    ECDriverType GetType() const override { return ECDriverType::Mock; }
    const char* GetName() const override { return "Mock / Virtual EC (Safe Simulation Mode)"; }
    ECDriverStatus GetStatus() const override { return ECDriverStatus::MockMode; }
    const char* GetStatusDescription() const override {
        return "Running in virtual simulation mode (no physical kernel driver loaded).";
    }

    void SetSimulatedSensorTemp(int sensorIdx, unsigned char tempC);
};

#endif // MOCK_EC_DRIVER_H
