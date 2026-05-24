#ifndef firstStart_H
#define firstStart_H
#include "database.h"
#include "config.h"
#include <Arduino.h>

InitReturnType checkDatabase();
void initDatabase();
void startAP();
static String urlDecode(const String& input);
static String extractParam(const String& query, const String& key);

#endif
