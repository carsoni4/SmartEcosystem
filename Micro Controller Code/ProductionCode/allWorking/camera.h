#ifndef CAMERA_H
#define CAMERA_H

#include <stdint.h>

void initCamera();
uint32_t cameraCapture();
bool cameraStartRead();
uint8_t cameraReadByte();
void cameraEndRead();

bool debugCameraSPI();

#endif