using ApiEmmet.Server;

var output = Console.OpenStandardOutput();
var log = Console.Error;
Console.SetOut(log);
if (args.Any(argument => argument is "--help" or "-h"))
{
    await log.WriteLineAsync(ServerOptions.Help);
    return 0;
}

ServerOptions options;
try
{
    options = ServerOptions.Parse(args);
}
catch (ArgumentException exception)
{
    await log.WriteLineAsync(exception.Message);
    return 2;
}

using var client = new HttpClient(new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false,
    UseDefaultCredentials = false
})
{
    Timeout = Timeout.InfiniteTimeSpan
};
return await ServerHost.RunAsync(Console.OpenStandardInput(), output, log, options, client);
