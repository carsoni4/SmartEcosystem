#include <WiFiS3.h>

//////////////////////
// AP SETTINGS
//////////////////////
char apSSID[] = "FishtankAP";
char apPass[] = "12345678";

WiFiServer server(80);

//////////////////////
// STORED VARIABLES
//////////////////////
String pairingCode = "Not Set";
String feedingInterval = "Not Set";
String userWiFiSSID = "";
String userWiFiPass = "";
bool savePressed = false;

//////////////////////
// ROOT CA
//////////////////////
const char* root_ca = R"EOF(-----BEGIN CERTIFICATE-----
MIIFazCCA1OgAwIBAgIRAIIQz7DSQONZRGPgu2OCiwAwDQYJKoZIhvcNAQELBQAw
TzELMAkGA1UEBhMCVVMxKTAnBgNVBAoTIEludGVybmV0IFNlY3VyaXR5IFJlc2Vh
cmNoIEdyb3VwMRUwEwYDVQQDEwxJU1JHIFJvb3QgWDEwHhcNMTUwNjA0MTEwNDM4
WhcNMzUwNjA0MTEwNDM4WjBPMQswCQYDVQQGEwJVUzEpMCcGA1UEChMgSW50ZXJu
ZXQgU2VjdXJpdHkgUmVzZWFyY2ggR3JvdXAxFTATBgNVBAMTDElTUkcgUm9vdCBY
MTCCAiIwDQYJKoZIhvcNAQEBBQADggIPADCCAgoCggIBAK3oJHP0FDfzm54rVygc
h77ct984kIxuPOZXoHj3dcKi/vVqbvYATyjb3miGbESTtrFj/RQSa78f0uoxmyF+
0TM8ukj13Xnfs7j/EvEhmkvBioZxaUpmZmyPfjxwv60pIgbz5MDmgK7iS4+3mX6U
A5/TR5d8mUgjU+g4rk8Kb4Mu0UlXjIB0ttov0DiNewNwIRt18jA8+o+u3dpjq+sW
T8KOEUt+zwvo/7V3LvSye0rgTBIlDHCNAymg4VMk7BPZ7hm/ELNKjD+Jo2FR3qyH
B5T0Y3HsLuJvW5iB4YlcNHlsdu87kGJ55tukmi8mxdAQ4Q7e2RCOFvu396j3x+UC
B5iPNgiV5+I3lg02dZ77DnKxHZu8A/lJBdiB3QW0KtZB6awBdpUKD9jf1b0SHzUv
KBds0pjBqAlkd25HN7rOrFleaJ1/ctaJxQZBKT5ZPt0m9STJEadao0xAH0ahmbWn
OlFuhjuefXKnEgV4We0+UXgVCwOPjdAvBbI+e0ocS3MFEvzG6uBQE3xDk3SzynTn
jh8BCNAw1FtxNrQHusEwMFxIt4I7mKZ9YIqioymCzLq9gwQbooMDQaHWBfEbwrbw
qHyGO0aoSCqI3Haadr8faqU9GY/rOPNk3sgrDQoo//fb4hVC1CLQJ13hef4Y53CI
rU7m2Ys6xt0nUW7/vGT1M0NPAgMBAAGjQjBAMA4GA1UdDwEB/wQEAwIBBjAPBgNV
HRMBAf8EBTADAQH/MB0GA1UdDgQWBBR5tFnme7bl5AFzgAiIyBpY9umbbjANBgkq
hkiG9w0BAQsFAAOCAgEAVR9YqbyyqFDQDLHYGmkgJykIrGF1XIpu+ILlaS/V9lZL
ubhzEFnTIZd+50xx+7LSYK05qAvqFyFWhfFQDlnrzuBZ6brJFe+GnY+EgPbk6ZGQ
3BebYhtF8GaV0nxvwuo77x/Py9auJ/GpsMiu/X1+mvoiBOv/2X/qkSsisRcOj/KK
NFtY2PwByVS5uCbMiogziUwthDyC3+6WVwW6LLv3xLfHTjuCvjHIInNzktHCgKQ5
ORAzI4JMPJ+GslWYHb4phowim57iaztXOoJwTdwJx4nLCgdNbOhdjsnvzqvHu7Ur
TkXWStAmzOVyyghqpZXjFaH3pO3JLF+l+/+sKAIuvtd7u+Nxe5AW0wdeRlN8NwdC
jNPElpzVmbUq4JUagEiuTDkHzsxHpFKVK7q4+63SM1N95R1NbdWhscdCb+ZAJzVc
oyi3B43njTOQ5yOf+1CceWxG1bQVs5ZufpsMljq4Ui0/1lvh+wjChP4kqKOJ2qxq
4RgqsahDYVvTH9w7jXbyLeiNdd8XM2w9U/t7y0Ff/9yi0GE44Za4rF2LN9d11TPA
mRGunUHBcnWEvgJBQl9nJEiU0Zsnvgc/ubhPgXRR4Xq37Z0j4r7g1SgEEzwxA57d
emyPxgcYxn/eR44/KJ4EBs+lVDR3veyJm+kXQ99b21/+jh5Xos1AnX5iItreGCc=
-----END CERTIFICATE-----)EOF";


//////////////////////
// URL DECODE FUNC
//////////////////////
String urlDecode(String input) {
  String decoded = "";
  char temp[] = "0x00";
  for (int i = 0; i < input.length(); i++) {
    if (input[i] == '%') {
      temp[2] = input[i + 1];
      temp[3] = input[i + 2];
      decoded += (char) strtol(temp, NULL, 16);
      i += 2;
    } else if (input[i] == '+') {
      decoded += ' ';
    } else {
      decoded += input[i];
    }
  }
  return decoded;
}

//////////////////////
// SETUP
//////////////////////
void setup() {
  Serial.begin(9600);
  while (!Serial);

  Serial.println("Scanning for nearby Wi-Fi networks...");
  int n = WiFi.scanNetworks();
  Serial.println("Scan done!");
  if (n == 0) Serial.println("No networks found.");
  else {
    Serial.println("Found networks:");
    for (int i = 0; i < n; ++i) {
      Serial.print(i + 1); Serial.print(": "); Serial.println(WiFi.SSID(i));
    }
  }

  Serial.println("Starting Access Point...");
  int status = WiFi.beginAP(apSSID, apPass);
  if (status != WL_AP_LISTENING) {
    Serial.println("Failed to start AP!");
    while (true);
  }
  delay(2000);
  Serial.println("Access Point started! IP: " + WiFi.localIP().toString());
  server.begin();
}

//////////////////////
// CONNECT TO USER WIFI
//////////////////////
void connectToUserWiFi() {
  Serial.println("Shutting down AP...");
  WiFi.end();
  delay(1000);

  Serial.println("Connecting to user WiFi: " + userWiFiSSID);
  WiFi.begin(userWiFiSSID.c_str(), userWiFiPass.c_str());
  unsigned long start = millis();
  while (WiFi.status() != WL_CONNECTED) {
    delay(500);
    Serial.print(".");
    if (millis() - start > 20000) {
      Serial.println("\nFailed to connect!");
      return;
    }
  }
  Serial.println("\nConnected to Wi-Fi! IP: " + WiFi.localIP().toString());

  // Send pairing code over HTTPS
  sendPairingCode(pairingCode);
}

//////////////////////
// SEND PAIRING CODE
//////////////////////
void sendPairingCode(String code) {
  WiFiSSLClient client;
  client.setCACert(root_ca);

  const char* serverHost = "fishtankisu.duckdns.org";
  const int serverPort = 443;
  String postData = "\"" + code + "\"";  // Wrap code in quotes for raw JSON string

  if (!client.connect(serverHost, serverPort)) {
    Serial.println("Connection failed!");
    return;
  }

  client.println("POST /api/device/register HTTP/1.1");
  client.println("Host: " + String(serverHost));
  client.println("Content-Type: application/json");
  client.print("Content-Length: ");
  client.println(postData.length());
  client.println();
  client.print(postData);

  unsigned long timeout = millis();
  while (client.connected() && !client.available()) {
    if (millis() - timeout > 5000) break;
    delay(10);
  }

  Serial.println("Server response:");
  while (client.available()) {
    Serial.write(client.read());
  }

  client.stop();
}

//////////////////////
// LOOP
//////////////////////
void loop() {
  if (savePressed) {
    savePressed = false;
    connectToUserWiFi();
    return;
  }

  WiFiClient client = server.available();
  if (!client) return;

  String requestLine = client.readStringUntil('\r');
  client.flush();

  //////////////////////
  // PARSE INPUT
  //////////////////////
  if (requestLine.startsWith("GET /?")) {
    int queryStart = requestLine.indexOf("/?") + 2;
    int queryEnd = requestLine.indexOf(" HTTP/");
    String query = requestLine.substring(queryStart, queryEnd);

    int pairingStart = query.indexOf("pairing=");
    int wifiStart = query.indexOf("wifi=");
    int passStart = query.indexOf("wifipass=");

    if (pairingStart >= 0) {
      int pairingEnd = query.indexOf("&", pairingStart);
      if (pairingEnd == -1) pairingEnd = query.length();
      pairingCode = urlDecode(query.substring(pairingStart + 8, pairingEnd));
    }

    if (wifiStart >= 0) {
      int wifiEnd = query.indexOf("&", wifiStart);
      if (wifiEnd == -1) wifiEnd = query.length();
      userWiFiSSID = urlDecode(query.substring(wifiStart + 5, wifiEnd));
    }

    if (passStart >= 0) {
      int passEnd = query.indexOf("&", passStart);
      if (passEnd == -1) passEnd = query.length();
      userWiFiPass = urlDecode(query.substring(passStart + 9, passEnd));
    }

    Serial.println("New Settings:");
    Serial.println("Pairing Code: " + pairingCode);
    Serial.println("WiFi SSID: " + userWiFiSSID);
    Serial.println("WiFi Pass: " + userWiFiPass);

    savePressed = true;
  }

  //////////////////////
  // SEND RESPONSE
  //////////////////////
  client.println("HTTP/1.1 200 OK");
  client.println("Content-type:text/html");
  client.println("Connection: close");
  client.println();

  client.println("<!DOCTYPE html><html><head><meta name='viewport' content='width=device-width, initial-scale=1'><title>Fishtank Setup</title>");
  client.println("<style>body{font-family:Arial;background:#0f172a;color:white;text-align:center;margin:0;} .container{max-width:400px;margin:auto;padding:20px;} input,select{width:100%;padding:12px;margin:10px 0;border-radius:8px;border:none;font-size:16px;} button{width:100%;padding:12px;background:#22c55e;color:white;border:none;border-radius:8px;font-size:18px;} .card{background:#1e293b;padding:20px;border-radius:12px;margin-top:20px;}</style>");
  client.println("</head><body><div class='container'><h1>Fishtank Setup</h1>");
  client.println("<div class='card'><p><b>Pairing Code:</b> " + pairingCode + "</p></div>");

  client.println("<form action='/' method='GET'>");
  client.println("<input type='text' name='pairing' placeholder='Pairing Code' required>");

  // WiFi dropdown
  client.println("<select name='wifi' required>");
  client.println("<option value=''>Select WiFi</option>");
  int n = WiFi.scanNetworks();
  for (int i = 0; i < n; i++) {
    String ssidOption = "<option value='" + String(WiFi.SSID(i)) + "'>" + String(WiFi.SSID(i)) + "</option>";
    client.println(ssidOption);
  }
  client.println("</select>");

  client.println("<input type='password' name='wifipass' placeholder='WiFi Password' required>");
  client.println("<button type='submit'>Save Settings</button></form>");
  client.println("</div></body></html>");
  client.println();

  client.stop();
}