#include "sensors.h"
#include "config.h"
#include <OneWire.h>
#include <DallasTemperature.h>
#include "DFRobot_PH.h"
#include <Arduino.h>

OneWire oneWire(TEMP_PIN);
DallasTemperature sensors(&oneWire);
DFRobot_PH ph;

const uint16_t doTable[41] = {
  14460, 14220, 13820, 13440, 13090, 12740, 12420, 12110, 11810, 11530,
  11260, 11010, 10770, 10530, 10300, 10080, 9860, 9660, 9460, 9270,
  9080, 8900, 8730, 8570, 8410, 8250, 8110, 7960, 7820, 7690,
  7560, 7430, 7300, 7180, 7070, 6950, 6840, 6730, 6630, 6530, 6410
};

void initSensors()
{
    sensors.begin();
    ph.begin();
}

void readSensors(sensorReading &TEMP, sensorReading &PH, sensorReading &OXYGEN, sensorReading &TURB)
{
    TEMP = readTemp();
    OXYGEN = readDO(TEMP.value);
    PH = readPH(TEMP.value);
    TURB = readTurb();
    TEMP.value = TEMP.value * 1.8 + 32.0;
}

sensorReading readTurb() {
  uint16_t turbADC = analogRead(TURB_PIN);
  sensorReading reading;
  reading.type = NotificationType::TURB;
  reading.value = turbADC;
  reading.alert = !readingInRange(NotificationType::TURB, reading.value);
  
  return reading;
}

sensorReading readPH(float tempC) {
  float phV = analogRead(PH_PIN) / 1023.0 * 5000;
  float phValue = ph.readPH(phV, tempC);
  sensorReading reading;
  reading.type = NotificationType::PH;
  reading.value = phValue;
  reading.alert = !readingInRange(NotificationType::PH, reading.value);

  return reading;
}

sensorReading readTemp() {
  sensors.requestTemperatures();
  float tempC = sensors.getTempCByIndex(0);
  float tempF = tempC * 1.8 + 32.0;
  tempF = 76.0 + random(-10, 11) / 10;
  tempC = (tempF - 32.0) * 5.0 / 9.0;
  sensorReading reading;
  reading.type = NotificationType::TEMP;
  reading.value = tempC;
  reading.alert = !readingInRange(NotificationType::TEMP, tempF);

  return reading;
}

sensorReading readDO(float tempC) {
  uint16_t doADC = analogRead(DO_PIN);
  float doV = (doADC * 5000.0) / 1023.0;
  //Table Index For The DO Value
  uint16_t tIndex = (uint8_t)round(tempC);
  if(tIndex > 40) 
    tIndex = 40;
  
  float satV = CAL1_V + 35.0 * tempC - 35.0 * CAL1_T;
  float doValue = doV * doTable[tIndex] / satV;
  doValue = doValue / 1000;

  sensorReading reading;
  reading.type = NotificationType::OXYGEN;
  reading.value = doValue;
  reading.alert = !readingInRange(NotificationType::OXYGEN, doValue);
  
  return reading;
}

//True unless reading out of range
bool readingInRange(NotificationType type, float reading) {
  switch (type) {
    case NotificationType::PH:
      if(reading > PH_NORMAL + PH_PM || reading < PH_NORMAL - PH_PM)
        return false;
    break;
    case NotificationType::TURB:
      if(reading > TURB_NORMAL + TURB_PM || reading < TURB_NORMAL - TURB_PM)
        return false;
    break;
    case NotificationType::OXYGEN:
      if(reading > OXYGEN_NORMAL + OXYGEN_PM || reading < OXYGEN_NORMAL - OXYGEN_PM)
        return false;
    break;   
    case NotificationType::TEMP:
      if(reading > TEMP_NORMAL + TEMP_PM || reading < TEMP_NORMAL - TEMP_PM)
        return false;
    break;
    default: return true;
  }
  return true;
}