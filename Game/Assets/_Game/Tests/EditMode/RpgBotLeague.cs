using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using XadrezRpg.Combat;
using XadrezRpg.Pieces;

namespace XadrezRpg.Tests.EditMode
{
    public static class RpgBotLeague
    {
#if UNITY_EDITOR
        static CancellationTokenSource running;

        [UnityEditor.MenuItem("Xadrez RPG/IA/Torneio local (40 partidas)")]
        static async void PlayBothColors()
        {
            if (running != null) return;
            var cfg = UnityEngine.Resources.Load<RpgBalance>("RpgBalance");
            var profiles = new[] { cfg.easy.Snapshot(), cfg.medium.Snapshot(), cfg.hard.Snapshot() };
            var start = new RpgMatch(cfg).Copy();
            string folder = Path.GetFullPath("../tmp/BotLeague/" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            running = new CancellationTokenSource();
            var token = running.Token;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            UnityEditor.EditorApplication.quitting += Cancel;
            try
            {
                UnityEngine.Debug.Log("Torneio iniciado em " + folder);
                await Task.Run(() =>
                {
                    foreach (int seed in new[] { 17, 42, 91, 7, 35, 28, 11, 19, 50, 71 })
                        for (int tier = 0; tier < 2; tier++)
                            for (int swap = 0; swap < 2; swap++)
                                Game(start, profiles, seed, (RpgDifficulty)(tier + swap),
                                    (RpgDifficulty)(tier + 1 - swap), 100, folder, token);
                }, token);
                UnityEngine.Debug.Log("Torneio concluído em " + folder);
            }
            catch (OperationCanceledException) { UnityEngine.Debug.Log("Torneio interrompido em " + folder); }
            finally
            {
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Cancel;
                UnityEditor.EditorApplication.quitting -= Cancel;
                running.Dispose();
                running = null;
            }
        }

        [UnityEditor.MenuItem("Xadrez RPG/IA/Cancelar torneio")]
        static void Cancel() => running?.Cancel();
#endif

        public static void Game(RpgMatch startPosition, BotProfile[] profiles, int seed,
            RpgDifficulty light, RpgDifficulty dark, int limit, string folder, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Directory.CreateDirectory(folder);
            var m = startPosition.Copy();
            var random = new Random(seed);
            // Same legal opening for each color swap. No manual gold, HP or piece edits.
            int opening = 2 * (seed % 3);
            var notation = new StringBuilder();
            for (int i = 0; i < opening; i++)
            {
                var legal = m.AllActions();
                var start = legal[random.Next(legal.Count)];
                if (!m.Execute(start)) throw new InvalidOperationException();
                notation.Append($"{start.From}-{start.To} ");
            }
            using var log = new StreamWriter(Path.Combine(folder, $"{seed}-{light}-{dark}.csv"));
            log.AutoFlush = true;
            log.WriteLine("seed,opening,light,dark,action,side,level,ms,nodes,depth,deepest,hits,stop,buy,square,from,to,skill,result");
            for (int n = 1; n <= limit; n++)
            {
                var side = m.Turn;
                var level = side == PieceColor.Light ? light : dark;
                var result = RpgBot.Search(m, profiles[(int)level], random.Next(), token);
                token.ThrowIfCancellationRequested();
                var p = result.Plan;
                if (p.HasValue)
                {
                    if (m.PositionKey() != result.Key || !p.Value.Legal(m) ||
                        (p.Value.Purchase.HasValue && !m.Evolve(p.Value.Purchase.Value)) ||
                        !m.Execute(p.Value.Action))
                        throw new InvalidOperationException("Illegal plan");
                }
                string end = m.Winner.HasValue ? m.Winner.Value.ToString() :
                    !p.HasValue ? "NoActions" : n == limit ? "Limit" : "";
                log.WriteLine(FormattableString.Invariant($"{seed},{notation},{light},{dark},{n},{side},{level},{result.Milliseconds:F3},{result.Nodes},{result.Depth},{result.Deepest},{result.Hits},{result.Stop},{p?.Purchase?.Evolution},{p?.Purchase?.At},{p?.Action.From},{p?.Action.To},{p?.Action.Skill},{end}"));
                if (end.Length > 0) return;
            }
        }
    }
}
