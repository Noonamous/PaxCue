// Independent shared-mode WASAPI playback adapter.
// Explicit selected render endpoint only; no change to system default, no capture.
// SPDX-License-Identifier: MIT
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <functiondiscoverykeys_devpkey.h>
#include <wrl/client.h>
#include <propidl.h>
#include <cstdio>
#include <cstdint>
#include <algorithm>
#include <cstring>
#include <string>
#include <fcntl.h>
#include <io.h>
using Microsoft::WRL::ComPtr;
static void check(HRESULT hr,const char* op){if(FAILED(hr)){std::fprintf(stderr,"%s failed 0x%08lx\n",op,(unsigned long)hr);throw hr;}}
static std::string utf8(const wchar_t* value){
 if(!value)return {};int count=WideCharToMultiByte(CP_UTF8,0,value,-1,nullptr,0,nullptr,nullptr);if(count<1)return {};
 std::string text(size_t(count),'\0');WideCharToMultiByte(CP_UTF8,0,value,-1,text.data(),count,nullptr,nullptr);text.pop_back();for(char& c:text)if(c=='\r'||c=='\n'||c=='\t')c=' ';return text;
}
static ComPtr<IMMDeviceEnumerator> enumerate(){ComPtr<IMMDeviceEnumerator> e;check(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&e)),"enumerator");return e;}
static void list(){
 auto e=enumerate();ComPtr<IMMDeviceCollection> coll;check(e->EnumAudioEndpoints(eRender,DEVICE_STATE_ACTIVE,&coll),"list output devices");UINT n=0;check(coll->GetCount(&n),"device count");
 for(UINT i=0;i<n;++i){
  ComPtr<IMMDevice> d;if(FAILED(coll->Item(i,&d)))continue;LPWSTR id=nullptr;if(FAILED(d->GetId(&id)))continue;ComPtr<IPropertyStore> props;PROPVARIANT name;PropVariantInit(&name);
  if(SUCCEEDED(d->OpenPropertyStore(STGM_READ,&props))&&SUCCEEDED(props->GetValue(PKEY_Device_FriendlyName,&name))&&name.vt==VT_LPWSTR){auto label=utf8(name.pwszVal),key=utf8(id);std::printf("%s\t%s\n",label.c_str(),key.c_str());}
  PropVariantClear(&name);CoTaskMemFree(id);
 }
}
static int observePeak(const int16_t* pcm,size_t count){int peak=0;for(size_t i=0;i<count;i++)peak=(std::max)(peak,abs((int)pcm[i]));return peak;}
static void ready(){std::printf("READY\n");std::fflush(stdout);}
static void done(unsigned long long frames,int peak){std::printf("DONE %llu %d\n",frames,peak);std::fflush(stdout);}
static void discard(){
 // Synthetic sink: follows wall clock but never opens any endpoint.
 int16_t samples[960*2];unsigned long long frames=0;int peak=0;ready();
 while(size_t n=std::fread(samples,4,960,stdin)){frames+=n;peak=(std::max)(peak,observePeak(samples,n*2));Sleep(DWORD(n*1000/48000));}
 done(frames,peak);
}
static void render(const wchar_t* id){
 auto e=enumerate();ComPtr<IMMDevice> d;check(e->GetDevice(id,&d),"selected output unavailable");DWORD state=0;check(d->GetState(&state),"endpoint state");if(!(state&DEVICE_STATE_ACTIVE))throw E_FAIL;
 ComPtr<IMMEndpoint> endpoint;check(d.As(&endpoint),"selected endpoint type");EDataFlow flow;check(endpoint->GetDataFlow(&flow),"data flow");if(flow!=eRender)throw E_INVALIDARG;
 ComPtr<IAudioClient> client;check(d->Activate(__uuidof(IAudioClient),CLSCTX_INPROC_SERVER,nullptr,reinterpret_cast<void**>(client.GetAddressOf())),"activate render endpoint");
 WAVEFORMATEX fmt{};fmt.wFormatTag=WAVE_FORMAT_PCM;fmt.nChannels=2;fmt.nSamplesPerSec=48000;fmt.wBitsPerSample=16;fmt.nBlockAlign=4;fmt.nAvgBytesPerSec=192000;
 check(client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM|AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,1000000,0,&fmt,nullptr),"initialize shared PCM render");
 UINT32 capacity=0;check(client->GetBufferSize(&capacity),"render buffer size");if(!capacity)throw E_FAIL;
 ComPtr<IAudioRenderClient> sink;check(client->GetService(__uuidof(IAudioRenderClient),reinterpret_cast<void**>(sink.GetAddressOf())),"render client");check(client->Start(),"start selected endpoint");ready();
 int16_t samples[960*2];unsigned long long rendered=0;int peak=0;
 try{
  while(size_t n=std::fread(samples,4,960,stdin)){
   peak=(std::max)(peak,observePeak(samples,n*2));UINT32 sent=0;
   while(sent<n){
    UINT32 padding=0;check(client->GetCurrentPadding(&padding),"render padding");UINT32 available=capacity>padding?capacity-padding:0;
    if(!available){Sleep(3);continue;}UINT32 count=(std::min)(available,UINT32(n-sent));BYTE* dest=nullptr;check(sink->GetBuffer(count,&dest),"render buffer");std::memcpy(dest,samples+sent*2,size_t(count)*4);check(sink->ReleaseBuffer(count,0),"release render");sent+=count;rendered+=count;
   }
  }
  for(int i=0;i<100;i++){UINT32 padding=0;if(FAILED(client->GetCurrentPadding(&padding))||!padding)break;Sleep(3);}
  client->Stop();done(rendered,peak);
 }catch(...){client->Stop();throw;}
}
int wmain(int argc,wchar_t** argv){
 _setmode(_fileno(stdin),_O_BINARY);_setmode(_fileno(stdout),_O_BINARY);
 try{
  if(argc==2&&_wcsicmp(argv[1],L"--discard")==0){discard();return 0;}
  HRESULT co=CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(co))return 3;
  int result=0;try{if(argc==2&&_wcsicmp(argv[1],L"--list")==0)list();else if(argc==3&&_wcsicmp(argv[1],L"--render")==0)render(argv[2]);else result=2;}catch(...){result=4;}CoUninitialize();return result;
 }catch(...){return 5;}
}
