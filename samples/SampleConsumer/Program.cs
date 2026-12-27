using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Sample.UploadMetadata;
using Metadata = Sample.UploadMetadata.UploadMetadataRequestMetadata_36CB1B5E2031F8E93AA0002FBD6E9AE0;

internal static class Program
{
    private static string Digest(byte[] data)
    {
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "");
    }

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
            var expected = Encoding.UTF8.GetBytes("%PDF-1.7\nSynthetic sample document\n%%EOF\n");
            var digest = Digest(destination.ToArray());
            if (!source.CanRead || !destination.CanWrite || receipt.Bytes != source.Length ||
                receipt.Sha256 != Digest(source.ToArray()) || destination.Length != expected.Length || digest != Digest(expected))
                throw new InvalidDataException("Unexpected SampleApi transfer result.");
            Console.WriteLine($"Uploaded {receipt.Bytes} bytes ({receipt.Sha256}) and downloaded {destination.Length} bytes ({digest}).");
        }
    }
}
