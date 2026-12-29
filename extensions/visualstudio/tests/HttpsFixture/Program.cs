using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ApiEmmet.Server;

// Test-only stdio entry point. The production server never reads test trust settings.
var options=ServerOptions.Parse(args);
var output=Console.OpenStandardOutput();
Console.SetOut(Console.Error);
X509Certificate2 Issue()
{
    using var rsa=RSA.Create(2048);
    var request=new CertificateRequest("CN=localhost",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
    var names=new SubjectAlternativeNameBuilder();
    names.AddIpAddress(IPAddress.Loopback);
    request.CertificateExtensions.Add(names.Build());
    using var ephemeral=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1),DateTimeOffset.UtcNow.AddMinutes(10));
    return X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pfx),null);
}
using var trusted=Issue();
using var other=Issue();
var port=int.TryParse(Environment.GetEnvironmentVariable("API_EMMET_FIXTURE_PORT"),out int number)?number:0;
var builder=WebApplication.CreateBuilder();
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(server=>
{
    server.Listen(IPAddress.Loopback,port,l=>l.UseHttps(trusted));
    server.Listen(IPAddress.Loopback,0,l=>l.UseHttps(other));
});
await using var app=builder.Build();
var content=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"courier.json"));
var calls=0;
app.MapGet("/spec",()=>Results.Text(content,"application/json"));
app.MapGet("/once",()=>Interlocked.Increment(ref calls)==1 ? Results.Text(content) : Results.StatusCode(500));
app.MapGet("/redirect",()=>Results.Redirect("http://127.0.0.1:1/never"));
app.MapGet("/large",()=>Results.Text(new string(' ',2*1024*1024)));
app.MapGet("/bad",()=>Results.Bytes([0xff,0xfe,0x00],"application/octet-stream"));
if (options.AllowRemote)
{
    await app.StartAsync();
    Console.Error.WriteLine(string.Join(" ",app.Urls));
}
using var client=new HttpClient(new SocketsHttpHandler
{
    AllowAutoRedirect=false,UseCookies=false,UseProxy=false,
    SslOptions=new() { CertificateChainPolicy=new() {
        TrustMode=X509ChainTrustMode.CustomRootTrust,CustomTrustStore={trusted},DisableCertificateDownloads=true } }
});
return await ServerHost.RunAsync(Console.OpenStandardInput(),output,Console.Error,options,client);
