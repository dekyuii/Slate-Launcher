#define COBJMACROS
#include <windows.h>
#include <d3d9.h>
#include <GL/gl.h>
#include <jni.h>
#define API __declspec(dllexport)
static IDirect3D9Ex* api;
static IDirect3DDevice9Ex* dev;
static IDirect3DSurface9 *shared,*target,*check;
static IDirect3DQuery9* fence;
static HANDLE link,object;
typedef BOOL (WINAPI *syncfn)(HANDLE,GLint,HANDLE*);
static syncfn acquire,release;
#define TRY(x) { HRESULT hr=(x); if(FAILED(hr))return hr; }
API HRESULT setup(HANDLE *handle,IDirect3DSurface9** surface){
 TRY(Direct3DCreate9Ex(D3D_SDK_VERSION,&api));
 D3DPRESENT_PARAMETERS pp={0};
 pp.Windowed=TRUE;pp.hDeviceWindow=GetDesktopWindow();pp.SwapEffect=D3DSWAPEFFECT_DISCARD;
 pp.BackBufferWidth=pp.BackBufferHeight=1;
 TRY(IDirect3D9Ex_CreateDeviceEx(api,0,D3DDEVTYPE_HAL,pp.hDeviceWindow,D3DCREATE_MULTITHREADED|D3DCREATE_HARDWARE_VERTEXPROCESSING|D3DCREATE_FPU_PRESERVE,&pp,NULL,&dev));
 TRY(IDirect3DDevice9Ex_CreateRenderTarget(dev,960,540,D3DFMT_A8R8G8B8,D3DMULTISAMPLE_NONE,0,FALSE,&shared,handle));
 if(surface){
  TRY(IDirect3DDevice9Ex_CreateRenderTarget(dev,960,540,D3DFMT_A8R8G8B8,D3DMULTISAMPLE_NONE,0,FALSE,&target,NULL));
  TRY(IDirect3DDevice9Ex_CreateQuery(dev,D3DQUERYTYPE_EVENT,&fence));
  *surface=target;
 }
 return 0;
}
API HRESULT consume(){
 TRY(IDirect3DDevice9Ex_StretchRect(dev,shared,NULL,target,NULL,D3DTEXF_NONE));
 TRY(IDirect3DQuery9_Issue(fence,D3DISSUE_END));
 HRESULT r;ULONGLONG limit=GetTickCount64()+2000;
 while((r=IDirect3DQuery9_GetData(fence,NULL,0,D3DGETDATA_FLUSH))==S_FALSE)
  if(GetTickCount64()>limit)return E_FAIL;
 return r;
}
// Validation only. Never called in the timed frame path.
API HRESULT sample(unsigned* p){
 if(!check){TRY(IDirect3DDevice9Ex_CreateOffscreenPlainSurface(dev,960,540,D3DFMT_A8R8G8B8,D3DPOOL_SYSTEMMEM,&check,NULL));}
 TRY(IDirect3DDevice9Ex_GetRenderTargetData(dev,target,check));
 D3DLOCKED_RECT r;TRY(IDirect3DSurface9_LockRect(check,&r,NULL,D3DLOCK_READONLY));
 for(int y=0;y<540;y++)memcpy(p+960*y,(char*)r.pBits+y*r.Pitch,960*4);
 return IDirect3DSurface9_UnlockRect(check);
}
API void cleanup(){
 if(fence)IDirect3DQuery9_Release(fence);
 if(check)IDirect3DSurface9_Release(check);
 if(target)IDirect3DSurface9_Release(target);
 if(shared)IDirect3DSurface9_Release(shared);
 if(dev)IDirect3DDevice9Ex_Release(dev);
 if(api)IDirect3D9Ex_Release(api);fence=NULL;check=target=shared=NULL;dev=NULL;api=NULL;
}
JNIEXPORT jint JNICALL Java_lab_Probe_open(JNIEnv* e,jclass c,jlong id,jint rb){
 HANDLE h=(HANDLE)(intptr_t)id;
 HRESULT r=setup(&h,NULL);if(FAILED(r))return r;
 HANDLE (WINAPI *connect)(void*)=(void*)wglGetProcAddress("wglDXOpenDeviceNV");
 HANDLE (WINAPI *attach)(HANDLE,void*,GLuint,GLenum,GLenum)=(void*)wglGetProcAddress("wglDXRegisterObjectNV");
 BOOL (WINAPI *share)(void*,HANDLE)=(void*)wglGetProcAddress("wglDXSetResourceShareHandleNV");
 acquire=(syncfn)wglGetProcAddress("wglDXLockObjectsNV");
 release=(syncfn)wglGetProcAddress("wglDXUnlockObjectsNV");
 if(!connect||!attach||!share||!acquire||!release)return 1;
 if(!(link=connect(dev)))return 2;
 if(!share(shared,h))return 3;
 object=attach(link,shared,rb,0x8D41,2);
 return object?0:4;
}
JNIEXPORT jboolean JNICALL Java_lab_Probe_lock(JNIEnv* e,jclass c,jboolean start){
 return (start?acquire:release)(link,1,&object)!=0;
}
JNIEXPORT void JNICALL Java_lab_Probe_close(JNIEnv* e,jclass c){
 BOOL (WINAPI *detach)(HANDLE,HANDLE)=(void*)wglGetProcAddress("wglDXUnregisterObjectNV");
 BOOL (WINAPI *disconnect)(HANDLE)=(void*)wglGetProcAddress("wglDXCloseDeviceNV");
 detach(link,object);disconnect(link);cleanup();
}


