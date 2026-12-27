// Local operator-controlled video input using Windows Media Foundation.
// No audio/microphone access, no writing frames to disk, no automatic activation.
// SPDX-License-Identifier: MIT
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <wrl/client.h>
#include <cstdio>
#include <cstdint>
#include <vector>
#include <string>
#include <atomic>
#include <thread>
#include <fcntl.h>
#include <io.h>
using Microsoft::WRL::ComPtr;
static std::atomic_bool stop{false};
static void check(HRESULT hr,const char* what){if(FAILED(hr)){std::fprintf(stderr,"%s failed: 0x%08lx\n",what,(unsigned long)hr);throw hr;}}
static std::string utf8(const wchar_t* w){if(!w)return "";int n=WideCharToMultiByte(CP_UTF8,0,w,-1,nullptr,0,nullptr,nullptr);if(n<=1)return "";std::string out(n,'\0');WideCharToMultiByte(CP_UTF8,0,w,-1,out.data(),n,nullptr,nullptr);out.pop_back();return out;}
static void list(){
 ComPtr<IMFAttributes> a;check(MFCreateAttributes(&a,1),"device attributes");check(a->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE,MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID),"video device type");
 IMFActivate** devices=nullptr;UINT32 count=0;check(MFEnumDeviceSources(a.Get(),&devices,&count),"enumerate cameras");
 for(UINT32 i=0;i<count;i++){LPWSTR name=nullptr,link=nullptr;UINT32 len=0;if(SUCCEEDED(devices[i]->GetAllocatedString(MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME,&name,&len))&&SUCCEEDED(devices[i]->GetAllocatedString(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK,&link,&len)))std::printf("%s\t%s\n",utf8(name).c_str(),utf8(link).c_str());CoTaskMemFree(name);CoTaskMemFree(link);devices[i]->Release();}
 CoTaskMemFree(devices);
}
static bool send(const void* data,size_t len){return std::fwrite(data,1,len,stdout)==len;}
static bool header(UINT32 w,UINT32 h){const char magic[8]={'S','T','C','A','M','0','1',0};return send(magic,8)&&send(&w,4)&&send(&h,4)&&std::fflush(stdout)==0;}
static void synthetic(){
 UINT32 w=160,h=90;header(w,h);std::vector<BYTE> pixels(w*h*4);
 for(int frame=0;frame<300&&!stop;frame++){for(UINT32 y=0;y<h;y++)for(UINT32 x=0;x<w;x++){size_t t=(size_t(y)*w+x)*4;pixels[t]=y<h/2?10:210;pixels[t+1]=frame%2?60:100;pixels[t+2]=y<h/2?220:20;pixels[t+3]=255;}if(!send(pixels.data(),pixels.size())||std::fflush(stdout)!=0)break;Sleep(33);}
}
static void camera(const wchar_t* link){
 if(!link||!*link)throw E_INVALIDARG;
 ComPtr<IMFMediaSource> source;
 try{
  ComPtr<IMFAttributes> a;check(MFCreateAttributes(&a,2),"capture attributes");check(a->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE,MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID),"video source");check(a->SetString(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK,link),"selected device");check(MFCreateDeviceSource(a.Get(),&source),"open selected camera (check Windows camera permission)");
  ComPtr<IMFAttributes> readerAttr;check(MFCreateAttributes(&readerAttr,1),"reader attributes");check(readerAttr->SetUINT32(MF_SOURCE_READER_ENABLE_ADVANCED_VIDEO_PROCESSING,TRUE),"video processing");
  ComPtr<IMFSourceReader> reader;check(MFCreateSourceReaderFromMediaSource(source.Get(),readerAttr.Get(),&reader),"camera reader");
  check(reader->SetStreamSelection(MF_SOURCE_READER_ALL_STREAMS,FALSE),"disable streams");check(reader->SetStreamSelection(MF_SOURCE_READER_FIRST_VIDEO_STREAM,TRUE),"video only");
  ComPtr<IMFMediaType> type;check(MFCreateMediaType(&type),"video output type");check(type->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video),"video major");check(type->SetGUID(MF_MT_SUBTYPE,MFVideoFormat_RGB32),"RGB32");
  check(MFSetAttributeSize(type.Get(),MF_MT_FRAME_SIZE,640,480),"640x480 request");check(MFSetAttributeRatio(type.Get(),MF_MT_FRAME_RATE,30,1),"30fps request");
  check(reader->SetCurrentMediaType(MF_SOURCE_READER_FIRST_VIDEO_STREAM,nullptr,type.Get()),"camera format");type.Reset();check(reader->GetCurrentMediaType(MF_SOURCE_READER_FIRST_VIDEO_STREAM,&type),"actual format");
  UINT32 w=0,h=0;check(MFGetAttributeSize(type.Get(),MF_MT_FRAME_SIZE,&w,&h),"actual size");if(w<16||h<16||w>1920||h>1080)throw E_FAIL;
  if(!header(w,h))throw E_FAIL;
  std::vector<BYTE> packed(size_t(w)*h*4);
  while(!stop){DWORD flags=0;ComPtr<IMFSample> sample;check(reader->ReadSample(MF_SOURCE_READER_FIRST_VIDEO_STREAM,0,nullptr,&flags,nullptr,&sample),"read camera frame");if(flags&(MF_SOURCE_READERF_ENDOFSTREAM|MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED))break;if(!sample)continue;
   ComPtr<IMFMediaBuffer> buf;check(sample->ConvertToContiguousBuffer(&buf),"frame buffer");ComPtr<IMF2DBuffer> twoD;
   if(SUCCEEDED(buf.As(&twoD))){BYTE* row=nullptr;LONG pitch=0;check(twoD->Lock2D(&row,&pitch),"lock 2D frame");if(std::abs(pitch)<LONG(w*4)){twoD->Unlock2D();throw E_FAIL;}for(UINT32 y=0;y<h;y++)std::memcpy(packed.data()+size_t(y)*w*4,row+ptrdiff_t(y)*pitch,w*4);twoD->Unlock2D();}
   else{BYTE* mem=nullptr;DWORD len=0;check(buf->Lock(&mem,nullptr,&len),"lock frame");UINT32 st=0;LONG pitch=0;if(SUCCEEDED(type->GetUINT32(MF_MT_DEFAULT_STRIDE,&st)))pitch=static_cast<LONG>(st);else check(MFGetStrideForBitmapInfoHeader(MFVideoFormat_RGB32.Data1,w,&pitch),"default stride");size_t step=size_t(std::abs(pitch));if(step<w*4||len<step*h){buf->Unlock();throw E_FAIL;}for(UINT32 y=0;y<h;y++){UINT32 row=pitch<0?h-1-y:y;std::memcpy(packed.data()+size_t(y)*w*4,mem+size_t(row)*step,w*4);}buf->Unlock();}
   for(size_t i=3;i<packed.size();i+=4)packed[i]=255;
   if(!send(packed.data(),packed.size())||std::fflush(stdout)!=0)break;
  }
  reader.Reset();source->Shutdown();source.Reset();
 }catch(...){if(source)source->Shutdown();throw;}
}
int wmain(int argc,wchar_t** argv){
 if(argc<2)return 2;_setmode(_fileno(stdout),_O_BINARY);_setmode(_fileno(stdin),_O_BINARY);
 if(std::wcscmp(argv[1],L"--synthetic")==0){std::thread([]{std::getchar();stop=true;}).detach();synthetic();return 0;}
 HRESULT co=CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(co))return 3;HRESULT mf=MFStartup(MF_VERSION,MFSTARTUP_FULL);if(FAILED(mf)){CoUninitialize();return 3;}
 int result=0;try{if(std::wcscmp(argv[1],L"--list")==0)list();else if(argc==3&&std::wcscmp(argv[1],L"--camera")==0){std::thread([]{std::getchar();stop=true;}).detach();camera(argv[2]);}else result=2;}
 catch(...){result=4;}MFShutdown();CoUninitialize();return result;
}
