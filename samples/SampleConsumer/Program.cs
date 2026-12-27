using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Sample.UploadMetadata;
using Metadata = Sample.UploadMetadata.UploadMetadataRequestMetadata_36CB1B5E2031F8E93AA0002FBD6E9AE0;

internal static class Program
{
    private static async Task Main()
    {
        using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }))
        using (var source = new MemoryStream(new byte[] { 1, 2, 3 }))
        using (var destination = new MemoryStream())
        {
            client.BaseAddress = new Uri("http://127.0.0.1:51839/");
            var receipt = await ApiClient.UploadMetadataAsync(client,
                new Metadata { Category = "test" }, "Sample", new ApiEmmetTransfer.UploadFile(source, "sample.pdf"));
            await Sample.DownloadSecure.ApiClient.DownloadSecureAsync(client, destination, async (request, token) =>
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "synthetic-transfer-token");
                request.Headers.Add("X-Fixture-Key", "synthetic-transfer-key");
                await Task.CompletedTask;
            });
            if (receipt.Bytes != 3 || destination.Length < 4 || destination.GetBuffer()[0] != '%')
                throw new InvalidDataException("Unexpected SampleApi transfer result.");
            Console.WriteLine($"Uploaded {receipt.Bytes} bytes and downloaded {destination.Length} bytes.");
        }
    }
}
