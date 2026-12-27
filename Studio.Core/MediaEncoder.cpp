// Independent Windows Media Foundation H.264 encoder. Reads raw bottom-up
// BGR24 frames from stdin; writes an MP4 file, without audio or desktop capture.
// SPDX-License-Identifier: MIT
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <wrl/client.h>
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <vector>
#include <fcntl.h>
#include <io.h>
using Microsoft::WRL::ComPtr;
static void check(HRESULT hr,const char* operation){
 if(FAILED(hr)){std::fprintf(stderr,"%s failed: HRESULT 0x%08lx\n",operation,(unsigned long)hr);throw hr;}
}
static void common(IMFMediaType* type,UINT32 width,UINT32 height,UINT32 fps){
 check(type->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video),"major type");
 check(type->SetUINT32(MF_MT_INTERLACE_MODE,MFVideoInterlace_Progressive),"progressive");
 check(MFSetAttributeSize(type,MF_MT_FRAME_SIZE,width,height),"frame size");
 check(MFSetAttributeRatio(type,MF_MT_FRAME_RATE,fps,1),"frame rate");
 check(MFSetAttributeRatio(type,MF_MT_PIXEL_ASPECT_RATIO,1,1),"pixel aspect");
}
static int probe(const wchar_t* path){
 HRESULT co=CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(co))return 3;
 HRESULT mf=MFStartup(MF_VERSION,MFSTARTUP_FULL);if(FAILED(mf)){CoUninitialize();return 3;}
 int result=0;try{
  ComPtr<IMFSourceReader> reader;check(MFCreateSourceReaderFromURL(path,nullptr,&reader),"source reader");
  ComPtr<IMFMediaType> type;check(MFCreateMediaType(&type),"decode type");check(type->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video),"decode major");check(type->SetGUID(MF_MT_SUBTYPE,MFVideoFormat_NV12),"decode NV12");
  check(reader->SetCurrentMediaType(MF_SOURCE_READER_FIRST_VIDEO_STREAM,nullptr,type.Get()),"set decode media type");check(reader->GetCurrentMediaType(MF_SOURCE_READER_FIRST_VIDEO_STREAM,&type),"actual decode type");UINT32 w=0,h=0;check(MFGetAttributeSize(type.Get(),MF_MT_FRAME_SIZE,&w,&h),"decoded size");
  ComPtr<IMFSample> sample;for(int i=0;i<100&&!sample;i++){DWORD flags=0;check(reader->ReadSample(MF_SOURCE_READER_FIRST_VIDEO_STREAM,0,nullptr,&flags,nullptr,&sample),"read frame");if(flags&MF_SOURCE_READERF_ENDOFSTREAM)break;}
  if(!sample)throw E_FAIL;ComPtr<IMFMediaBuffer> buffer;check(sample->ConvertToContiguousBuffer(&buffer),"decoded buffer");BYTE* bytes=nullptr;DWORD len=0;check(buffer->Lock(&bytes,nullptr,&len),"decoded lock");
  UINT32 stride=w;type->GetUINT32(MF_MT_DEFAULT_STRIDE,&stride);if(len<size_t(stride)*h||stride<w||stride>w*4){buffer->Unlock();throw E_FAIL;}
  unsigned top=bytes[size_t(h/4)*stride+w/2],bottom=bytes[size_t(h*3/4)*stride+w/2];buffer->Unlock();std::printf("%u %u %u %u\n",w,h,top,bottom);
 }catch(...){result=4;}MFShutdown();CoUninitialize();return result;
}

static int probeAudio(const wchar_t* path){
 HRESULT co=CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(co))return 3;HRESULT mf=MFStartup(MF_VERSION,MFSTARTUP_FULL);if(FAILED(mf)){CoUninitialize();return 3;}
 int ret=0;try{ComPtr<IMFSourceReader> r;check(MFCreateSourceReaderFromURL(path,nullptr,&r),"AAC probe reader");ComPtr<IMFMediaType> t;check(MFCreateMediaType(&t),"PCM output");check(t->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Audio),"audio major");check(t->SetGUID(MF_MT_SUBTYPE,MFAudioFormat_PCM),"PCM requested");check(t->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE,16),"PCM bits");
 check(r->SetCurrentMediaType(MF_SOURCE_READER_FIRST_AUDIO_STREAM,nullptr,t.Get()),"PCM decode");t.Reset();check(r->GetCurrentMediaType(MF_SOURCE_READER_FIRST_AUDIO_STREAM,&t),"audio actual type");UINT32 rate=0,ch=0,bits=0;check(t->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND,&rate),"decoded rate");check(t->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS,&ch),"decoded channels");check(t->GetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE,&bits),"decoded bits");if(bits!=16)throw E_FAIL;
 int peak=0;uint64_t count=0;while(true){DWORD flags=0;ComPtr<IMFSample> s;check(r->ReadSample(MF_SOURCE_READER_FIRST_AUDIO_STREAM,0,nullptr,&flags,nullptr,&s),"read AAC");if(flags&MF_SOURCE_READERF_ENDOFSTREAM)break;if(!s)continue;ComPtr<IMFMediaBuffer> b;check(s->ConvertToContiguousBuffer(&b),"PCM buffer");BYTE* data=nullptr;DWORD len=0;check(b->Lock(&data,nullptr,&len),"PCM lock");for(DWORD i=0;i+1<len;i+=2){int value=static_cast<int16_t>((unsigned)data[i]|((unsigned)data[i+1]<<8));int amp=value<0?-value:value;if(amp>peak)peak=amp;}count+=len/(ch*2);b->Unlock();}
 std::printf("%u %u %llu %d\n",rate,ch,(unsigned long long)count,peak);
 }catch(...){ret=4;}MFShutdown();CoUninitialize();return ret;
}

int wmain(int argc,wchar_t** argv){
 if(argc==3&&std::wcscmp(argv[1],L"--probe")==0)return probe(argv[2]);if(argc==3&&std::wcscmp(argv[1],L"--probe-audio")==0)return probeAudio(argv[2]);
 bool audio=argc==6&&std::wcscmp(argv[5],L"--audio")==0;if(argc!=5&&!audio){std::fprintf(stderr,"Usage: MediaEncoder file width height fps\n");return 2;}
 UINT32 w=static_cast<UINT32>(std::wcstoul(argv[2],nullptr,10)),h=static_cast<UINT32>(std::wcstoul(argv[3],nullptr,10)),fps=static_cast<UINT32>(std::wcstoul(argv[4],nullptr,10));
 if(w<16||h<16||w>1920||h>1080||w%2||h%2||fps<1||fps>60||(audio&&48000%fps!=0))return 2;
 _setmode(_fileno(stdin),_O_BINARY);
 HRESULT co=CoInitializeEx(nullptr,COINIT_MULTITHREADED);
 if(FAILED(co)){std::fprintf(stderr,"COM initialization failed\n");return 3;}
 HRESULT mf=MFStartup(MF_VERSION,MFSTARTUP_FULL);if(FAILED(mf)){CoUninitialize();return 3;}
 int result=0;
 try{
  ComPtr<IMFSinkWriter> writer;
  ComPtr<IMFAttributes> attributes;check(MFCreateAttributes(&attributes,2),"writer attributes");
  // Software or hardware choice is controlled by Windows. The input is local app pixels only.
  check(attributes->SetUINT32(MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS,FALSE),"software transform");
  check(MFCreateSinkWriterFromURL(argv[1],nullptr,attributes.Get(),&writer),"MP4 writer");
  ComPtr<IMFMediaType> out;check(MFCreateMediaType(&out),"output media type");common(out.Get(),w,h,fps);
  check(out->SetGUID(MF_MT_SUBTYPE,MFVideoFormat_H264),"H264");
  check(out->SetUINT32(MF_MT_AVG_BITRATE,w>=1920?12000000:w>=1280?7000000:3000000),"bitrate");check(out->SetUINT32(MF_MT_YUV_MATRIX,MFVideoTransferMatrix_BT709),"matrix");
  DWORD stream=0;check(writer->AddStream(out.Get(),&stream),"add stream");
  ComPtr<IMFMediaType> in;check(MFCreateMediaType(&in),"input media type");common(in.Get(),w,h,fps);
  check(in->SetGUID(MF_MT_SUBTYPE,MFVideoFormat_NV12),"NV12");
  check(in->SetUINT32(MF_MT_DEFAULT_STRIDE,w),"stride");check(in->SetUINT32(MF_MT_YUV_MATRIX,MFVideoTransferMatrix_BT709),"matrix");
  check(in->SetUINT32(MF_MT_FIXED_SIZE_SAMPLES,TRUE),"fixed frame");
  check(in->SetUINT32(MF_MT_SAMPLE_SIZE,w*h*3/2),"sample size");
  check(writer->SetInputMediaType(stream,in.Get(),nullptr),"set input media type");
  DWORD audioStream=0;const UINT32 samplesPerFrame=48000/fps;
  if(audio){
   ComPtr<IMFMediaType> aout;check(MFCreateMediaType(&aout),"AAC output type");check(aout->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Audio),"audio major");check(aout->SetGUID(MF_MT_SUBTYPE,MFAudioFormat_AAC),"AAC subtype");check(aout->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND,48000),"AAC rate");check(aout->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS,2),"AAC channels");check(aout->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE,16),"AAC bits");check(aout->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND,16000),"AAC average bitrate");check(aout->SetUINT32(MF_MT_AAC_PAYLOAD_TYPE,0),"AAC raw payload");check(writer->AddStream(aout.Get(),&audioStream),"add AAC stream");
   ComPtr<IMFMediaType> ain;check(MFCreateMediaType(&ain),"PCM input type");check(ain->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Audio),"PCM audio");check(ain->SetGUID(MF_MT_SUBTYPE,MFAudioFormat_PCM),"PCM subtype");check(ain->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND,48000),"PCM rate");check(ain->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS,2),"PCM channels");check(ain->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE,16),"PCM bits");check(ain->SetUINT32(MF_MT_AUDIO_BLOCK_ALIGNMENT,4),"PCM block");check(ain->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND,192000),"PCM bytes");check(writer->SetInputMediaType(audioStream,ain.Get(),nullptr),"AAC input");
  }
  check(writer->BeginWriting(),"begin writing");
  const size_t stride=(w*3+3)&~size_t(3),size=stride*h;std::vector<unsigned char> bgr(size),pcm(audio?samplesPerFrame*4:0);uint64_t frame=0;
  while(true){
   size_t got=std::fread(bgr.data(),1,size,stdin);if(got==0){if(std::ferror(stdin))throw E_FAIL;break;}if(got!=size){std::fprintf(stderr,"Incomplete frame\n");throw E_FAIL;}
   if(frame>=uint64_t(fps)*3600)throw E_FAIL;if(audio&&std::fread(pcm.data(),1,pcm.size(),stdin)!=pcm.size()){std::fprintf(stderr,"Incomplete PCM packet\n");throw E_FAIL;}
   ComPtr<IMFMediaBuffer> buffer;check(MFCreateMemoryBuffer(w*h*3/2,&buffer),"frame buffer");
   BYTE* target=nullptr;check(buffer->Lock(&target,nullptr,nullptr),"lock frame");
      auto clamp=[](int v){return static_cast<BYTE>(v<0?0:v>255?255:v);};
   auto pixel=[&](UINT32 x,UINT32 y){return bgr.data()+size_t(h-1-y)*stride+x*3;};
   for(UINT32 y=0;y<h;y++)for(UINT32 x=0;x<w;x++){const auto* q=pixel(x,y);int B=q[0],G=q[1],R=q[2];target[size_t(y)*w+x]=clamp(16+((47*R+157*G+16*B+128)>>8));}
   BYTE* uv=target+w*h;
   for(UINT32 y=0;y<h;y+=2)for(UINT32 x=0;x<w;x+=2){int B=0,G=0,R=0;for(UINT32 dy=0;dy<2;dy++)for(UINT32 dx=0;dx<2;dx++){const auto*q=pixel(x+dx,y+dy);B+=q[0];G+=q[1];R+=q[2];}B=(B+2)/4;G=(G+2)/4;R=(R+2)/4;size_t off=size_t(y/2)*w+x;uv[off]=clamp(128+((-26*R-87*G+112*B+128)>>8));uv[off+1]=clamp(128+((112*R-102*G-10*B+128)>>8));}
   check(buffer->Unlock(),"unlock frame");check(buffer->SetCurrentLength(w*h*3/2),"frame length");
   ComPtr<IMFSample> sample;check(MFCreateSample(&sample),"sample");check(sample->AddBuffer(buffer.Get()),"sample buffer");
   LONGLONG pts=(LONGLONG)(frame*10000000/fps),next=(LONGLONG)((frame+1)*10000000/fps);check(sample->SetSampleTime(pts),"sample time");check(sample->SetSampleDuration(next-pts),"sample duration");check(writer->WriteSample(stream,sample.Get()),"write sample");
   if(audio){ComPtr<IMFMediaBuffer> ab;check(MFCreateMemoryBuffer((DWORD)pcm.size(),&ab),"PCM buffer");BYTE* ap=nullptr;check(ab->Lock(&ap,nullptr,nullptr),"PCM lock");std::memcpy(ap,pcm.data(),pcm.size());check(ab->Unlock(),"PCM unlock");check(ab->SetCurrentLength((DWORD)pcm.size()),"PCM length");ComPtr<IMFSample> as;check(MFCreateSample(&as),"audio sample");check(as->AddBuffer(ab.Get()),"audio sample buffer");check(as->SetSampleTime(pts),"audio sample time");check(as->SetSampleDuration(next-pts),"audio sample duration");check(writer->WriteSample(audioStream,as.Get()),"write audio sample");}
   frame++;
  }
  if(frame==0)throw E_FAIL;
  check(writer->Finalize(),"finalize");std::fprintf(stderr,"Encoded %llu frames\n",(unsigned long long)frame);
 }catch(HRESULT){result=4;}catch(...){result=5;}
 MFShutdown();CoUninitialize();return result;
}
