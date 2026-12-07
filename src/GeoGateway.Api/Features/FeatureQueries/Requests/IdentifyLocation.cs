namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal readonly record struct IdentifyLocation(double Longitude, double Latitude, double RadiusMeters);
