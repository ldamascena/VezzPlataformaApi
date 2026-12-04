using Vezz.Domain.Common;

namespace Vezz.Domain.Empresas;

/// <summary>Posição para uso com GPS.</summary>
public sealed record Coordenadas
{
    private Coordenadas() { }
    private Coordenadas(double latitude, double longitude) => (Latitude, Longitude) = (latitude, longitude);

    public double Latitude { get; private set; }
    public double Longitude { get; private set; }

    public static Result<Coordenadas> Criar(double latitude, double longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180
            ? new Coordenadas(latitude, longitude)
            : EmpresaErros.CoordenadasInvalidas;
}
