#ifndef SENSORS_H
#define SENSORS_H

#include "config.h"

//Init
void initSensors();

//Reading Sensors
void readSensors(sensorReading &TEMP, sensorReading &PH, sensorReading &OXYGEN, sensorReading &TURB);
sensorReading readTurb();
sensorReading readDO(float tempC);
sensorReading readPH(float tempC);
sensorReading readTemp();

//Validate Sensor Reading
bool readingInRange(NotificationType type, float reading);

#endif