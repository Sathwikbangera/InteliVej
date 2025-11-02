using AiDarSearchApi.Models;

namespace AiDarSearchApi.Services
{
    public static class DarCandidateExtensions
    {
        public static SuggestionDto ToDto(this DarCandidate candidate)
        {
            if (candidate?.Data == null)
                return null;

            return new SuggestionDto
            {
                Id = candidate.Data.DARid ?? Guid.NewGuid().ToString(),
                Vejnavn = candidate.Data.Vejnavn,
                Housenr = candidate.Data.Husnr,
                Postnr = candidate.Data.Postnr,
                City = candidate.Data.By,
                Lat = candidate.Data.Lat,
                Lon = candidate.Data.Lon,
                DisplayLabel = $"{candidate.Data.Vejnavn} {candidate.Data.Husnr}, {candidate.Data.Postnr} {candidate.Data.By}",
                Source = "DAR",
                Score = 0
            };
        }
    }
}
