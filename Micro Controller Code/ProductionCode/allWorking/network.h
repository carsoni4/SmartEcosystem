#ifndef NETWORK_H
#define NETWORK_H

#include "config.h"
#include <Arduino.h>

void connectToWifi(bool firstTime);
void sendSensorData(sensorReading TEMP, sensorReading PH, sensorReading OXYGEN, sensorReading TURB);
void sendImage();
void sendNotification(sensorReading reading);
void pairDevice(String code);
void getFeedInfo();

#endif