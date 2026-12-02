using QRCoder;

namespace DigitalPainting.Api.Services;

public static class QrService
{
    public static string GenerateSvgDataUri(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        var svgQr = new SvgQRCode(data);
        var svg = svgQr.GetGraphic(6);
        var bytes = System.Text.Encoding.UTF8.GetBytes(svg);
        return $"data:image/svg+xml;base64,{Convert.ToBase64String(bytes)}";
    }
}
