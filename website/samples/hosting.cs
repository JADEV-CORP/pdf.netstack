#:sdk Microsoft.NET.Sdk.Web
#:project ../../src/PdfNetStack.Extensions.Hosting/PdfNetStack.Extensions.Hosting.csproj
// since: 1.4
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Options;
using PdfNetStack;
using PdfNetStack.Drawing;
using PdfNetStack.Extensions.Hosting;
using PdfNetStack.Fonts;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// What appsettings.json would hold, added in memory so the sample runs on its own.
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["PdfNetStack:Optimizer:Preset"] = "Balanced",
    ["PdfNetStack:Optimizer:Linearize"] = "true",
    ["PdfNetStack:Limits:MaxInputBytes"] = "104857600",
    ["PdfNetStack:Limits:Timeout"] = "00:00:30",
});

#region register
builder.Services.AddPdfNetStack(builder.Configuration.GetSection(PdfNetStackOptions.SectionName));
#endregion

#region code
// Runs after the configuration is bound. The options are records: change them with `with`.
builder.Services.AddPdfNetStack(o => o.Optimizer = o.Optimizer with { MaxImageDpi = 150 });
#endregion

WebApplication app = builder.Build();

#region endpoint
app.MapPost("/compress", async (HttpRequest request, HttpResponse response, IPdfOptimizer optimizer, CancellationToken cancellationToken) =>
{
    response.ContentType = "application/pdf";
    await optimizer.OptimizeAsync(request.Body, response.Body, cancellationToken);
});
#endregion

#region telemetry
// The names OpenTelemetry subscribes to, read here with a plain MeterListener.
using var listener = new MeterListener();
listener.InstrumentPublished = (instrument, l) =>
{
    if (instrument.Meter.Name == PdfNetStackTelemetry.Name)
    {
        l.EnableMeasurementEvents(instrument);
    }
};
listener.SetMeasurementEventCallback<double>((instrument, value, tags, state) => Console.WriteLine($"{instrument.Name}: {value:0.###} {instrument.Unit}"));
listener.SetMeasurementEventCallback<long>((instrument, value, tags, state) => Console.WriteLine($"{instrument.Name}: {value} {instrument.Unit}"));
listener.Start();
#endregion

// Instead of app.Run(), which would wait for requests: one optimization through the registered
// service, on a document made here. A web app's working folder is its project folder, so the
// sample reads and writes no files.
PdfDocument made = PdfDocument.Create();
for (int i = 1; i <= 3; i++)
{
    using PdfGraphics g = made.Pages.Add(PdfRectangle.A4).CreateGraphics();
    g.DrawString($"Page {i}", PdfStandardFont.Helvetica, 24, PdfColor.Black, 72, 100);
}
byte[] upload = made.ToArray(new PdfSaveOptions { Optimize = false });

IPdfOptimizer service = app.Services.GetRequiredService<IPdfOptimizer>();
using var input = new MemoryStream(upload);
using var output = new MemoryStream();
PdfOptimizationResult result = await service.OptimizeAsync(input, output);
Console.WriteLine($"{result.Disposition}, linearized: {result.Statistics.Linearized}");

#region limits
// Code that opens documents itself reads the host's limits.
PdfLimits limits = app.Services.GetRequiredService<IOptions<PdfLimits>>().Value;
using PdfDocument doc = PdfDocument.Open(upload, new PdfLoadOptions { Limits = limits });
Console.WriteLine($"{doc.Pages.Count} pages, at most {limits.MaxInputBytes:N0} bytes in, {limits.Timeout.TotalSeconds} s a call");
#endregion
