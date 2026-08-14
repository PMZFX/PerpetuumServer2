using Perpetuum.Host.Requests;
using Perpetuum.Services.Actions;

namespace Perpetuum.RequestHandlers.Zone.MissionRequests
{
    public class MissionGetSupply : IRequestHandler<IZoneRequest>
    {
        private readonly IMissionActionService _missions;

        public MissionGetSupply(IMissionActionService missions)
        {
            _missions = missions;
        }

        public void HandleRequest(IZoneRequest request)
        {
            var structureEid = request.Data.GetOrDefault<long>(k.eid);
            var context = new GameActionContext(request.Session.Character, GameActionSource.Client);
            var result = _missions.UseItemSupply(context, new MissionItemSupplyAction(structureEid));
            Message.Builder.SetCommand(Commands.AlarmStart).WithData(result).ToClient(request.Session).Send();
        }
    }
}
