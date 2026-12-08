using System.Reflection;
using Heico.Core.Common;
using Heico.Server;
using Heico.Server.Router;

namespace Heico.Tests;

// AgentServer keeps its verified agents in a private table and has no public
// way to list them, but tests need them: to count the runners, and to send
// requests through one. The table is read by reflection, here and nowhere
// else. If the field is renamed, every test using Runners fails with the
// message below rather than with a confusing error somewhere else.
internal static class AgentServerExtensions
{
    private static readonly FieldInfo PendingField =
        typeof(AgentServer).GetField("_pending", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("AgentServer has no _pending field any more; update AgentServerExtensions in the tests.");

    private static readonly FieldInfo ActiveField =
        typeof(AgentServer).GetField("_active", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("AgentServer has no _active field any more; update AgentServerExtensions in the tests.");

    private static readonly FieldInfo SlotsField =
        typeof(SlotTable<Server.Router.Connection>).GetField("_slots", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("SlotTable has no _slots field any more; update AgentServerExtensions in the tests.");

    // An extension property (C# 14) rather than a method, so that tests read
    // listener.Runners as if the server had it.
    extension(AgentServer server)
    {
        // The verified runners connected right now: the agent table holds
        // only connections that passed the handshake.
        public IReadOnlyList<Server.Router.Connection> Runners
        {
            get
            {
                var table = (SlotTable<Server.Router.Connection>)ActiveField.GetValue(server)!;
                var slots = (Server.Router.Connection?[])SlotsField.GetValue(table)!;
                return slots.Where(slot => slot != null).Select(slot => slot!).ToArray();
            }
        }

        // Connections in the handshake table, including ones whose header
        // is still being read.
        public int PendingCount()
        {
            return ((SlotTable<Server.Router.Connection>)PendingField.GetValue(server)!).Count;
        }
    }
}
