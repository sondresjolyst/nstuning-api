using Mapster;
using nstuning_api.Features.DynoRuns;
using nstuning_api.Models;

namespace nstuning_api.Profiles
{
    public class MappingProfile : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<DynoRun, DynoRunDto>()
                .Map(dest => dest.HasReport, src => src.Report != null)
                .Map(dest => dest.ReportFileName, src => src.Report != null ? src.Report.FileName : null);
        }
    }
}
