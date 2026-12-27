// Explicit Presenter Studio process-only audio loopback.
// Never captures other programs, system-wide audio, or a physical microphone.
// SPDX-License-Identifier: MIT
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <tlhelp32.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <audioclientactivationparams.h>
#include <wrl/client.h>
#include <wrl/implements.h>
#include <propidl.h>
#include <cstdio>
#include <cstdint>
#include <vector>
#include <atomic>
#include <thread>
#include <cmath>
#include <fcntl.h>
#include <io.h>
using Microsoft::WRL::ComPtr;
using Microsoft::WRL::RuntimeClass;
using Microsoft::WRL::RuntimeClassFlags;
using Microsoft::WRL::ClassicCom;
using Microsoft::WRL::FtmBase;
static std::atomic_bool stop{false};
static void check(HRESULT hr,const char* operation){if(FAILED(hr)){std::fprintf(stderr,"%s failed: HRESULT 0x%08lx\n",operation,(unsigned long)hr);throw hr;}}
static bool send(const void* p,size_t n){return std::fwrite(p,1,n,stdout)==n;}
static bool header(){const char magic[8]={'S','T','A','U','D','0','1',0};UINT32 rate=48000,channels=2,bits=16;return send(magic,8)&&send(&rate,4)&&send(&channels,4)&&send(&bits,4)&&std::fflush(stdout)==0;}
static void synthetic(){header();int16_t buffer[960*2];uint64_t sample=0;while(!stop&&sample<48000*10){for(int i=0;i<960;i++){int16_t v=(int16_t)(7000*std::sin(6.28318530718*440.0*double(sample++)/48000.0));buffer[2*i]=v;buffer[2*i+1]=v;}if(!send(buffer,sizeof(buffer))||std::fflush(stdout)!=0)break;Sleep(20);}}
static DWORD presenterParent(){
 DWORD parent=0;bool named=false;HANDLE snap=CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS,0);if(snap==INVALID_HANDLE_VALUE)return 0;
 PROCESSENTRY32W item{};item.dwSize=sizeof(item);
 if(Process32FirstW(snap,&item))do{if(item.th32ProcessID==GetCurrentProcessId()){parent=item.th32ParentProcessID;break;}}while(Process32NextW(snap,&item));
 if(parent&&Process32FirstW(snap,&item))do{if(item.th32ProcessID==parent){named=_wcsicmp(item.szExeFile,L"PresenterStudio.exe")==0;break;}}while(Process32NextW(snap,&item));
 CloseHandle(snap);return named?parent:0;
}
class Completion final:public RuntimeClass<RuntimeClassFlags<ClassicCom>,IActivateAudioInterfaceCompletionHandler,FtmBase>{
 public:HANDLE done=CreateEventW(nullptr,TRUE,FALSE,nullptr);HRESULT result=E_FAIL;ComPtr<IAudioClient> client;
 ~Completion(){if(done)CloseHandle(done);}
 STDMETHODIMP ActivateCompleted(IActivateAudioInterfaceAsyncOperation* op)override{
  ComPtr<IUnknown> obj;HRESULT activate=E_FAIL;HRESULT hr=op->GetActivateResult(&activate,&obj);result=FAILED(hr)?hr:activate;if(SUCCEEDED(result))result=obj.As(&client);SetEvent(done);return S_OK;
 }
};
static void capture(DWORD pid){
 AUDIOCLIENT_ACTIVATION_PARAMS params{};params.ActivationType=AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK;params.ProcessLoopbackParams.TargetProcessId=pid;params.ProcessLoopbackParams.ProcessLoopbackMode=PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE;
 PROPVARIANT pv{};pv.vt=VT_BLOB;pv.blob.cbSize=sizeof(params);pv.blob.pBlobData=reinterpret_cast<BYTE*>(&params);
 auto cb=Microsoft::WRL::Make<Completion>();if(!cb||!cb->done)throw E_FAIL;
 ComPtr<IActivateAudioInterfaceAsyncOperation> operation;check(ActivateAudioInterfaceAsync(VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK,__uuidof(IAudioClient),&pv,cb.Get(),&operation),"activate Presenter-only audio");
 if(WaitForSingleObject(cb->done,6000)!=WAIT_OBJECT_0)throw E_FAIL;check(cb->result,"audio activation");auto client=cb->client;
 WAVEFORMATEX wf{};wf.wFormatTag=WAVE_FORMAT_PCM;wf.nChannels=2;wf.nSamplesPerSec=48000;wf.wBitsPerSample=16;wf.nBlockAlign=4;wf.nAvgBytesPerSec=192000;
 check(client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_LOOPBACK|AUDCLNT_STREAMFLAGS_EVENTCALLBACK|AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM|AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,2000000,0,&wf,nullptr),"initialize process loopback PCM");
 HANDLE event=CreateEventW(nullptr,FALSE,FALSE,nullptr);if(!event)throw E_FAIL;
 try{
  check(client->SetEventHandle(event),"capture event");ComPtr<IAudioCaptureClient> source;check(client->GetService(__uuidof(IAudioCaptureClient),&source),"capture service");check(client->Start(),"start process audio");if(!header())throw E_FAIL;
  std::vector<BYTE> silence;
  while(!stop){WaitForSingleObject(event,100);UINT32 count=0;check(source->GetNextPacketSize(&count),"packet size");while(count&&!stop){BYTE* data=nullptr;UINT32 frames=0;DWORD flags=0;check(source->GetBuffer(&data,&frames,&flags,nullptr,nullptr),"get audio");bool ok;if(flags&AUDCLNT_BUFFERFLAGS_SILENT){silence.assign(size_t(frames)*4,0);ok=send(silence.data(),silence.size());}else ok=send(data,size_t(frames)*4);check(source->ReleaseBuffer(frames),"release audio");if(!ok||std::fflush(stdout)!=0){stop=true;break;}check(source->GetNextPacketSize(&count),"next packet");}}
  client->Stop();CloseHandle(event);
 }catch(...){client->Stop();CloseHandle(event);throw;}
}
int wmain(int argc,wchar_t** argv){
 if(argc!=2)return 2;_setmode(_fileno(stdin),_O_BINARY);_setmode(_fileno(stdout),_O_BINARY);
 std::thread([]{std::getchar();stop=true;}).detach();
 if(_wcsicmp(argv[1],L"--synthetic")==0){synthetic();return 0;}
 if(_wcsicmp(argv[1],L"--presenter")==0){DWORD pid=presenterParent();if(!pid){std::fprintf(stderr,"Only a running PresenterStudio parent may request app audio.\n");return 2;}HRESULT co=CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(co))return 3;int result=0;try{capture(pid);}catch(...){result=4;}CoUninitialize();return result;}
 return 2;
}
