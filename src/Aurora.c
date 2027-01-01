#define WIN32_LEAN_AND_MEAN
#define COBJMACROS
#include <windows.h>
#include <d3d11.h>
#include <dxgi1_2.h>
#include <stdint.h>
#include "shaders.h"

// One immediate context, owned by the visual thread. No calls from the APO.
// The panel reads back a small BGRA target. The cinema presents directly.
typedef struct {
    ID3D11Device *dev;
    ID3D11DeviceContext *ctx;
    ID3D11InputLayout *format;
    ID3D11Buffer *vertices,*indices,*uniforms;
    ID3D11VertexShader *screen,*model,*lights;
    ID3D11PixelShader *sky,*solid,*shell,*glow;
    ID3D11RasterizerState *raster;
    ID3D11DepthStencilState *ztest,*flat;
    ID3D11BlendState *add,*over;
    ID3D11Texture2D *color,*depth,*resolved,*stage;
    ID3D11RenderTargetView *rt;
    ID3D11DepthStencilView *ds;
    IDXGISwapChain *chain;
    UINT n,w,h,samples;
    HWND window;
    DXGI_ADAPTER_DESC info;
} Arena;

#define API __declspec(dllexport)
#define RELEASE(x) do{if(x){ (x)->lpVtbl->Release(x);(x)=NULL; }}while(0)
#define TRY(x) do{hr=(x);if (FAILED(hr)) goto fail;}while(0)
#define DEV(fn,...) a->dev->lpVtbl->fn(a->dev,__VA_ARGS__)
#define CTX(fn,...) a->ctx->lpVtbl->fn(a->ctx,__VA_ARGS__)
#define BGRA DXGI_FORMAT_B8G8R8A8_UNORM
#define CONST_SIZE (64*16)

static void clearSurfaces(Arena *a){
    if(a->ctx){ ID3D11DeviceContext_ClearState(a->ctx); }
    RELEASE(a->rt);RELEASE(a->ds);RELEASE(a->color);RELEASE(a->depth);
    RELEASE(a->resolved);RELEASE(a->stage);RELEASE(a->chain);
    if(a->ctx)ID3D11DeviceContext_Flush(a->ctx);
    a->w=a->h=0;a->window=NULL;
}
API void ArenaEnd(Arena *a){
    if(!a)return;
    clearSurfaces(a);
    RELEASE(a->raster);RELEASE(a->over);RELEASE(a->add);
    RELEASE(a->ztest);RELEASE(a->flat);RELEASE(a->format);
    RELEASE(a->vertices);RELEASE(a->indices);RELEASE(a->uniforms);
    RELEASE(a->model);RELEASE(a->lights);RELEASE(a->screen);
    RELEASE(a->sky);RELEASE(a->solid);RELEASE(a->shell);RELEASE(a->glow);
    RELEASE(a->ctx);RELEASE(a->dev);free(a);
}
static HRESULT newBuffer(Arena *a,UINT type,const void* data,UINT bytes,ID3D11Buffer **buf){
    D3D11_BUFFER_DESC desc={.ByteWidth=bytes,.Usage=data?D3D11_USAGE_IMMUTABLE:D3D11_USAGE_DEFAULT,.BindFlags=type};
    D3D11_SUBRESOURCE_DATA sd={.pSysMem=data};
    return DEV(CreateBuffer,&desc,data?&sd:NULL,buf);
}
static HRESULT adapter(Arena *a,IDXGIFactory **factory){
    IDXGIDevice *dev=NULL; IDXGIAdapter *gpu=NULL; HRESULT hr=S_OK;
    TRY(DEV(QueryInterface,&IID_IDXGIDevice,(void**)&dev));
    TRY(IDXGIDevice_GetAdapter(dev,&gpu));
    TRY(IDXGIAdapter_GetDesc(gpu,&a->info));
    if(factory)TRY(IDXGIAdapter_GetParent(gpu,&IID_IDXGIFactory,(void**)factory));
fail:
    RELEASE(gpu); RELEASE(dev);return hr;
}
API HRESULT ArenaStart(const float *vertices,int count,const unsigned *indices,int n,Arena **out,WCHAR *name){
    *out=NULL;
    if(count<3||n<3)return E_INVALIDARG;
    Arena *a=calloc(1,sizeof(*a));if(!a)return E_OUTOFMEMORY;
    HRESULT hr;D3D_FEATURE_LEVEL requested=D3D_FEATURE_LEVEL_11_0;
    TRY(D3D11CreateDevice(NULL,D3D_DRIVER_TYPE_HARDWARE,NULL,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
        &requested,1,D3D11_SDK_VERSION,&a->dev,NULL,&a->ctx));
    TRY(adapter(a,NULL));memcpy(name,a->info.Description,128*sizeof(WCHAR));name[127]=0;
    a->n=n;
    TRY(newBuffer(a,D3D11_BIND_VERTEX_BUFFER,vertices,count*28,&a->vertices));
    TRY(newBuffer(a,D3D11_BIND_INDEX_BUFFER,indices,n*4,&a->indices));
    TRY(newBuffer(a,D3D11_BIND_CONSTANT_BUFFER,NULL,CONST_SIZE,&a->uniforms));
    TRY(DEV(CreateVertexShader,ScreenVS,sizeof ScreenVS,NULL,&a->screen));
    TRY(DEV(CreateVertexShader,ModelVS,sizeof ModelVS,NULL,&a->model));
    TRY(DEV(CreateVertexShader,GleamVS,sizeof GleamVS,NULL,&a->lights));
    TRY(DEV(CreatePixelShader,SkyPS,sizeof SkyPS,NULL,&a->sky));
    TRY(DEV(CreatePixelShader,ModelPS,sizeof ModelPS,NULL,&a->solid));
    TRY(DEV(CreatePixelShader,ShellPS,sizeof ShellPS,NULL,&a->shell));
    TRY(DEV(CreatePixelShader,GleamPS,sizeof GleamPS,NULL,&a->glow));
    D3D11_INPUT_ELEMENT_DESC elems[]={
        {"POSITION",0,DXGI_FORMAT_R32G32B32_FLOAT,0,0,D3D11_INPUT_PER_VERTEX_DATA,0},
        {"NORMAL",0,DXGI_FORMAT_R32G32B32_FLOAT,0,12,D3D11_INPUT_PER_VERTEX_DATA,0},
        {"TEXCOORD",0,DXGI_FORMAT_R32_FLOAT,0,24,D3D11_INPUT_PER_VERTEX_DATA,0}};
    TRY(DEV(CreateInputLayout,elems,3,ModelVS,sizeof ModelVS,&a->format));
    D3D11_RASTERIZER_DESC rs={.FillMode=D3D11_FILL_SOLID,.CullMode=D3D11_CULL_NONE,.DepthClipEnable=TRUE,.MultisampleEnable=TRUE};
    TRY(DEV(CreateRasterizerState,&rs,&a->raster));
    D3D11_DEPTH_STENCIL_DESC ds={.DepthEnable=TRUE,.DepthWriteMask=D3D11_DEPTH_WRITE_MASK_ALL,.DepthFunc=D3D11_COMPARISON_LESS_EQUAL};
    TRY(DEV(CreateDepthStencilState,&ds,&a->ztest));
    ds.DepthEnable=FALSE;ds.DepthWriteMask=D3D11_DEPTH_WRITE_MASK_ZERO;
    TRY(DEV(CreateDepthStencilState,&ds,&a->flat));
    D3D11_BLEND_DESC bs={0};
    bs.RenderTarget[0]=(D3D11_RENDER_TARGET_BLEND_DESC){TRUE,D3D11_BLEND_SRC_ALPHA,D3D11_BLEND_INV_SRC_ALPHA,D3D11_BLEND_OP_ADD,
        D3D11_BLEND_ZERO,D3D11_BLEND_ONE,D3D11_BLEND_OP_ADD,D3D11_COLOR_WRITE_ENABLE_ALL};
    TRY(DEV(CreateBlendState,&bs,&a->over));
    bs.RenderTarget[0].DestBlend=D3D11_BLEND_ONE;
    TRY(DEV(CreateBlendState,&bs,&a->add));
    *out=a;return S_OK;
fail:
    ArenaEnd(a);return hr;
}
static HRESULT targets(Arena *a,UINT w,UINT h,HWND hwnd){
    HRESULT hr;IDXGIFactory *fac=NULL;
    clearSurfaces(a);
    UINT ms=w*h>4500000?2:4;
    for(;ms>1;ms/=2){
        UINT q=0,r=0;
        DEV(CheckMultisampleQualityLevels,BGRA,ms,&q);
        DEV(CheckMultisampleQualityLevels,DXGI_FORMAT_D32_FLOAT,ms,&r);
        if(q&&r)break;
    }
    a->samples=ms;
    D3D11_TEXTURE2D_DESC d={.Width=w,.Height=h,.MipLevels=1,.ArraySize=1,.Format=BGRA,
        .SampleDesc={ms,0},.Usage=D3D11_USAGE_DEFAULT,.BindFlags=D3D11_BIND_RENDER_TARGET};
    TRY(DEV(CreateTexture2D,&d,NULL,&a->color));
    TRY(DEV(CreateRenderTargetView,(ID3D11Resource*)a->color,NULL,&a->rt));
    d.BindFlags=D3D11_BIND_DEPTH_STENCIL;d.Format=DXGI_FORMAT_D32_FLOAT;
    TRY(DEV(CreateTexture2D,&d,NULL,&a->depth));
    TRY(DEV(CreateDepthStencilView,(ID3D11Resource*)a->depth,NULL,&a->ds));
    d.Format=BGRA;d.SampleDesc.Count=1;d.BindFlags=0;
    if(hwnd){
        TRY(adapter(a,&fac));
        DXGI_SWAP_CHAIN_DESC sd={
            .BufferDesc={.Width=w,.Height=h,.Format=BGRA},.SampleDesc={1,0},
            .BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT,.BufferCount=2,.OutputWindow=hwnd,
            .Windowed=TRUE,.SwapEffect=DXGI_SWAP_EFFECT_FLIP_DISCARD};
        TRY(IDXGIFactory_CreateSwapChain(fac,(IUnknown*)a->dev,&sd,&a->chain));
        IDXGIFactory_MakeWindowAssociation(fac,hwnd,DXGI_MWA_NO_ALT_ENTER);
        TRY(IDXGISwapChain_GetBuffer(a->chain,0,&IID_ID3D11Texture2D,(void**)&a->resolved));
    }else{
        if(ms>1)TRY(DEV(CreateTexture2D,&d,NULL,&a->resolved));
        d.Usage=D3D11_USAGE_STAGING;d.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
        TRY(DEV(CreateTexture2D,&d,NULL,&a->stage));
    }
    a->window=hwnd;a->w=w;a->h=h;RELEASE(fac);return S_OK;
fail:
    RELEASE(fac);clearSurfaces(a);return hr;
}

API void ArenaUnbind(Arena *a){if(a)clearSurfaces(a);}
API HRESULT ArenaDraw(Arena *a,UINT w,UINT h,float *values,HWND window,void *pixels,int stride){
    if(!a||w<1||h<1||w>16384||h>16384||(!window&&(!pixels||stride<(int)w*4)))return E_INVALIDARG;
    HRESULT hr=S_OK;
    if(w!=a->w||h!=a->h||window!=a->window)TRY(targets(a,w,h,window));
    CTX(UpdateSubresource,(ID3D11Resource*)a->uniforms,0,NULL,values,0,0);
    CTX(OMSetRenderTargets,1,&a->rt,a->ds);
    CTX(ClearDepthStencilView,a->ds,D3D11_CLEAR_DEPTH,1,0);
    D3D11_VIEWPORT vp={0,0,(FLOAT)w,(FLOAT)h,0,1};
    CTX(RSSetViewports,1,&vp);CTX(RSSetState,a->raster);
    CTX(IASetPrimitiveTopology,D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    CTX(IASetInputLayout,NULL);
    CTX(VSSetConstantBuffers,0,1,&a->uniforms);CTX(PSSetConstantBuffers,0,1,&a->uniforms);
    CTX(OMSetBlendState,NULL,NULL,~0u);CTX(OMSetDepthStencilState,a->flat,0);
    CTX(VSSetShader,a->screen,NULL,0);CTX(PSSetShader,a->sky,NULL,0);
    CTX(Draw,3,0);

    UINT step=28,offset=0;
    CTX(IASetInputLayout,a->format);
    CTX(IASetVertexBuffers,0,1,&a->vertices,&step,&offset);
    CTX(IASetIndexBuffer,a->indices,DXGI_FORMAT_R32_UINT,0);
    CTX(VSSetShader,a->model,NULL,0);CTX(PSSetShader,a->solid,NULL,0);
    CTX(OMSetBlendState,a->over,NULL,~0u);CTX(OMSetDepthStencilState,a->ztest,0);
    // Two instances share the immutable mesh. First comes the fading reflection.
    CTX(DrawIndexedInstanced,a->n,2,0,0,0);
    CTX(IASetInputLayout,NULL);CTX(OMSetDepthStencilState,a->flat,0);
    CTX(VSSetShader,a->screen,NULL,0);CTX(PSSetShader,a->shell,NULL,0);
    CTX(Draw,3,0);
    CTX(OMSetBlendState,a->add,NULL,~0u);
    CTX(VSSetShader,a->lights,NULL,0);CTX(PSSetShader,a->glow,NULL,0);
    if(values[6]>.5f){
        // On paper, adding light to white would erase every speaker pulse.
        CTX(Draw,6*44,0);
        CTX(OMSetBlendState,a->over,NULL,~0u);
        CTX(Draw,6*16,6*44);
        CTX(OMSetBlendState,a->add,NULL,~0u);
        CTX(Draw,6*(208+1500),6*60);
    }else CTX(Draw,6*(22+22+16+208+1500),0);
    CTX(OMSetRenderTargets,0,NULL,NULL);
    ID3D11Texture2D *src=a->color;
    if(a->samples>1){
        CTX(ResolveSubresource,(ID3D11Resource*)a->resolved,0,(ID3D11Resource*)a->color,0,BGRA);
        src=a->resolved;
    }
    if(window){
        if(a->samples==1)CTX(CopyResource,(ID3D11Resource*)a->resolved,(ID3D11Resource*)a->color);
        hr=IDXGISwapChain_Present(a->chain,1,DXGI_PRESENT_DO_NOT_WAIT);
        return hr==DXGI_ERROR_WAS_STILL_DRAWING?S_FALSE:hr;
    }
    CTX(CopyResource,(ID3D11Resource*)a->stage,(ID3D11Resource*)src);
    D3D11_MAPPED_SUBRESOURCE data;
    TRY(CTX(Map,(ID3D11Resource*)a->stage,0,D3D11_MAP_READ,0,&data));
    for(UINT j=0;j<h;j++) memcpy((char*)pixels+j*stride,(char*)data.pData+j*data.RowPitch,w*4);
    CTX(Unmap,(ID3D11Resource*)a->stage,0);
fail:
    return hr;
}
