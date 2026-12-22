using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.29.1: práce rozdělená na kroky (IEnumerator, i vnořené). Na pozadí běží po dávkách do časového limitu na snímek,
    /// Finish() ji dokončí hned (hráč na mapu vstoupil dřív). „yield return Task“ = počkat na pracovní vlákno.
    /// </summary>
    public class StepRunner
    {
        readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        Task wait;
        public bool Done => stack.Count == 0;
        /// <summary>Nejdelší jeden krok na pozadí (ms) a kde byl – pro test výkonu.</summary>
        public static float MaxStepMs;
        public static string MaxStepAt = "";
        public readonly string name;

        public StepRunner(string name, IEnumerator steps) { this.name = name; stack.Push(steps); }

        /// <summary>Jeden krok; false = čeká se na pracovní vlákno.</summary>
        bool Step(bool block)
        {
            if (wait != null)
            {
                if (!wait.IsCompleted) { if (!block) return false; try { wait.Wait(); } catch { } }   // chybu vyhodí až krok, který čte výsledek
                wait = null;
            }
            var top = stack.Peek();
            bool more;
            try { more = top.MoveNext(); }
            catch (System.Exception e) { Debug.LogException(e); stack.Clear(); return true; }
            if (!more) { stack.Pop(); return true; }
            if (top.Current is IEnumerator sub) stack.Push(sub);
            else if (top.Current is Task t) wait = t;
            return true;
        }

        /// <summary>Pracuje nejvýš budgetMs (vždy aspoň jeden krok).</summary>
        public void Run(float budgetMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            double last = 0;
            while (!Done)
            {
                string at = stack.Peek().GetType().ToString();
                if (!Step(false)) return;
                double now = sw.Elapsed.TotalMilliseconds;
                if (now - last > MaxStepMs) { MaxStepMs = (float)(now - last); MaxStepAt = name + " " + at; }
                if (now - last > 6.0 && LogSlow) Debug.Log("[STEP] " + name + " " + at + " " + (now - last).ToString("0.0") + " ms");
                last = now;
                if (now >= budgetMs) return;
            }
        }
        public static bool LogSlow;

        /// <summary>Výpočty na vláknech smí obsadit nejvýš polovinu procesoru, zbytek zůstává hře.</summary>
        public static readonly ParallelOptions Threads = new ParallelOptions { MaxDegreeOfParallelism = System.Math.Max(1, System.Environment.ProcessorCount / 2) };

        public void Finish() { while (!Done) Step(true); }

        /// <summary>Počká na rozdělanou práci na vlákně (než se zahodí objekty, se kterými pracuje).</summary>
        public void WaitTask() { if (wait != null) { try { wait.Wait(); } catch { } } }

        public static void RunAll(IEnumerator steps) => new StepRunner("sync", steps).Finish();
    }
}
