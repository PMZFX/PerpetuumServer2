using System;
using Perpetuum.Host.Requests;
using Perpetuum.Log;
using Perpetuum.Services.Actions;

namespace Perpetuum.RequestHandlers.Zone
{
    public class KioskSubmitItem : IRequestHandler<IZoneRequest>
    {
        private readonly IMissionActionService _missions;

        public KioskSubmitItem(IMissionActionService missions)
        {
            _missions = missions;
        }

        public void HandleRequest(IZoneRequest request)
        {
            var targetKioskEid = request.Data.GetOrDefault<long>(k.target);
            var itemEid = request.Data.GetOrDefault<long>(k.eid);
            var guidStr = request.Data.GetOrDefault<string>(k.guid);
            if (!Guid.TryParse(guidStr, out Guid guid))
            {
                Logger.Error("Guid parse error. " + guidStr + " " + request.Command);
                throw new PerpetuumException(ErrorCodes.SyntaxError);
            }

            var character = request.Session.Character;
            var context = new GameActionContext(character, GameActionSource.Client);
            MissionItemSubmitResult result = _missions.SubmitItem(
                context,
                new MissionItemSubmitAction(targetKioskEid, itemEid, guid));
            Message.Builder.SetCommand(Commands.ListContainer)
                .WithData(result.ContainerPayload)
                .ToCharacter(character)
                .Send();
        }
    }
}
