using Exiled.API.Features;
using Exiled.CustomItems.API;
using Exiled.CustomItems.API.Features;
using MoreDrink;
using System.Collections.Generic;


namespace Bundle
{
    public class Plugin : Plugin<Config>
    {
        public static Plugin Instance { get; private set; }
        public override string Name => "Bundle";
        public override string Prefix => "Bundle";
        public override string Author => "mrSashaman";
        public override Version Version => new Version(0, 0, 1);
        private TacticalBag _tacticalebag;



        public override void OnEnabled()
        {
            _tacticalebag = new TacticalBag();
            _tacticalebag.Register();

            Instance = this;
            Exiled.Events.Handlers.Server.WaitingForPlayers += OnWaitingForPlayers;

            base.OnEnabled();

        }
        public override void OnDisabled()
        {
            Exiled.Events.Handlers.Server.WaitingForPlayers -= OnWaitingForPlayers;

            _tacticalebag?.Unregister();
            _tacticalebag = null;

            Instance = this;
            base.OnDisabled();

        }

        private void OnWaitingForPlayers()
        {
            Log.Info("Welcome to Bundle!");
            Log.Info($"Version: {Version}");
            Log.Info($"Author: {Author}");
        }

    }
}
