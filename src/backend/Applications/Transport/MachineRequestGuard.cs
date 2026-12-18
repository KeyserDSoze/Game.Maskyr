using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Game.Maskyr.Transport.Internal;

// Shared application-edge policy; linked into the independent local harness.
// Never deserialize or buffer unauthenticated machine request bodies.
internal static class MachineRequestGuard
{
    internal const int MaximumBodyBytes=4096;

    public static void Use(WebApplication app,PathString prefix,Func<HttpContext,bool> accepts)
    {
        app.Use(async (HttpContext http,RequestDelegate next)=>
        {
            if(!http.Request.Path.StartsWithSegments(prefix,StringComparison.OrdinalIgnoreCase))
            {
                await next(http);
                return;
            }

            http.Response.Headers.CacheControl="no-store";
            if(http.Request.Headers.ContainsKey("Origin")||!accepts(http))
            {
                http.Response.StatusCode=StatusCodes.Status401Unauthorized;
                return;
            }
            if(http.Request.ContentLength>MaximumBodyBytes)
            {
                http.Response.StatusCode=StatusCodes.Status413PayloadTooLarge;
                return;
            }
            if(http.Request.ContentLength==0)
            {
                await next(http);
                return;
            }

            // One bounded buffer covers declared and streaming/chunked bodies.
            var buffer=new byte[MaximumBodyBytes+1];
            int used=0;
            using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted))
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(5));
                try
                {
                    while(used<buffer.Length)
                    {
                        int read=await http.Request.Body.ReadAsync(buffer.AsMemory(used),deadline.Token);
                        if(read==0)break;
                        used+=read;
                    }
                }
                catch(OperationCanceledException) when(!http.RequestAborted.IsCancellationRequested)
                {
                    http.Response.StatusCode=StatusCodes.Status408RequestTimeout;
                    return;
                }
            }
            if(used>MaximumBodyBytes)
            {
                http.Response.StatusCode=StatusCodes.Status413PayloadTooLarge;
                return;
            }

            var original=http.Request.Body;
            using var bounded=new MemoryStream(buffer,0,used,writable:false);
            http.Request.Body=bounded;
            try{await next(http);}
            catch(BadHttpRequestException error) when(!http.Response.HasStarted)
            {
                http.Response.StatusCode=error.StatusCode;
            }
            finally{http.Request.Body=original;}
        });
    }
}
