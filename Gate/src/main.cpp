// Heltec WiFi LoRa 32 V3. Use a voltage-free contact, isolated from the gate actuator.
#include <Arduino.h>
#include <RadioLib.h>
#include <Preferences.h>
#include <esp_system.h>

SX1262 radio = new Module(8,14,12,13);
Preferences cfg;
struct Packet {
  uint32_t group, boot, sequence, event, age;
  uint16_t millivolts;
  uint8_t open, version;
};
static_assert(sizeof(Packet)==24,"Protocol layout");
Packet p{};
constexpr int sensor=4;
bool raw,stable;
volatile uint32_t lastFall;
void IRAM_ATTR captureOpen(){lastFall=millis();}
uint32_t changed,lastSend,lastOpen,reading;
int repeats;
volatile bool received;
void IRAM_ATTR onPacket(){received=true;}
bool ready=false;
void setup(){
  Serial.begin(115200);
  Serial.setTimeout(200);
  pinMode(sensor,INPUT_PULLUP);
  pinMode(35,OUTPUT);
  cfg.begin("race",false);
  p.group=cfg.getUInt("group",0);
  unsigned freq=cfg.getUInt("khz",0);
  unsigned power=cfg.getUInt("power",0);
  if(!p.group || !freq || !power)return;
  SPI.begin(9,11,10,8);
  int rc=radio.begin(freq/1000.f,125,7,5,0x12,power,8,1.8);
  if(rc!=RADIOLIB_ERR_NONE){Serial.printf("RADIO ERROR %d\n",rc);return;}
  p.boot=esp_random()|1;
  p.version=1;
  stable=raw=digitalRead(sensor)==LOW;
  changed=millis();
#ifdef GATE_TX
  attachInterrupt(digitalPinToInterrupt(sensor),captureOpen,FALLING);
#endif
#ifndef GATE_TX
  radio.setPacketReceivedAction(onPacket);
  if(radio.startReceive()!=RADIOLIB_ERR_NONE)return;
#endif
  ready=true;
}
void loop(){
  if(Serial.available()){
    String line=Serial.readStringUntil('\n');
    unsigned khz,id,power;
    if(sscanf(line.c_str(),"CONFIG %u %u %u",&khz,&id,&power)==3 &&
       khz>=863000 && khz<=928000 && id && power>=1 && power<=14){
      cfg.putUInt("khz",khz);cfg.putUInt("group",id);cfg.putUInt("power",power);
      Serial.println("SAVED");Serial.flush();ESP.restart();
    }
  }
  if(!ready){Serial.println("OFFLINE Configure radio");delay(500);return;}
#ifdef GATE_TX
  uint32_t now=millis();
  bool value=digitalRead(sensor)==LOW;
  if(value!=raw){raw=value;changed=now;}
  if(raw!=stable && now-changed>=12){
    stable=raw;
    if(stable){++p.event;uint32_t edge=lastFall;lastOpen=now-edge<300?edge:changed;repeats=3;}
    else {repeats=0;lastSend=now-2000;}
  }
  // A blocking transmission can occupy the radio for one packet.
  if((repeats && (repeats==3 || now-lastSend>=150)) || now-lastSend>=2000){
    if(now-reading>10000 || !reading){
      pinMode(37,OUTPUT);digitalWrite(37,LOW);delay(10);
      p.millivolts=analogReadMilliVolts(1)*4.9f;
      pinMode(37,INPUT);reading=millis();
    }
    ++p.sequence;p.open=stable;
    lastSend=millis();p.age=p.event?lastSend-lastOpen:0;
    digitalWrite(35,HIGH);
    int rc=radio.transmit((uint8_t*)&p,sizeof(p));
    digitalWrite(35,LOW);
    if(rc!=RADIOLIB_ERR_NONE)Serial.printf("TX ERROR %d\n",rc);
    if(repeats)--repeats;
  }
  delay(1);
#else
  if(!received){delay(1);return;}
  received=false;
  Packet r{};
  size_t length=radio.getPacketLength();
  int rc=radio.readData((uint8_t*)&r,sizeof(r));
  int strength=radio.getRSSI();
  if(radio.startReceive()!=RADIOLIB_ERR_NONE)ready=false;
  if(rc==RADIOLIB_ERR_NONE && length==sizeof(r) && r.version==1 && r.group==p.group){
    Serial.printf("G1,%lu,%lu,%lu,%u,%lu,%u,%d\n",(unsigned long)r.boot,
      (unsigned long)r.sequence,(unsigned long)r.event,r.open,(unsigned long)r.age,
      r.millivolts,strength);
  }
#endif
}
