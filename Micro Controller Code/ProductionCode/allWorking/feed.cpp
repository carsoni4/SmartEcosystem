#include <Arduino.h>
#include <Servo.h>
#include "config.h"
#include "light.h"

Servo feederServo;

void feed(int rotations) {
  int startingAngle = 132;
  int endingAngle = 160;
  int angleGrowthPace = 260;


  for(int i = 1; i < rotations; i++) {
    int currentMaxAngle = map(i, 0, angleGrowthPace, startingAngle, endingAngle);
    currentMaxAngle = constrain(currentMaxAngle, startingAngle, endingAngle);

    //Moving Forwards?
    for (int pos = 0; pos <= currentMaxAngle; pos += 1) {
      feederServo.write(pos);
      delay(3);  
    }

    delay(50);
    
    //Moving Backwards?
    for (int pos = currentMaxAngle; pos >= 0; pos -= 1) {
      feederServo.write(pos);
      delay(2);
    }
    //Delay between rotations
    delay(1000);
  }
  
  // OLD CARSONS FEEDER CODE
  // for(int i = 0; i < rotations; i++) {
  //   for(int x = 0; x < 180; x+=2) {
  //     delay(20);
  //     feederServo.write(x);
  //   }
  //   delay(1000);
    
  //   for(int y = 180; y > 0; y-= 2) {
  //     delay(20);
  //     feederServo.write(y);
  //   }
  // }
}

void initFeeder() {
  if(!feederServo.attach(SERVO_PIN)) {
    Serial.println("SERVO ERROR");
    while(1) {
      generalError(NotificationType::SETUP);
    }
  }
}
