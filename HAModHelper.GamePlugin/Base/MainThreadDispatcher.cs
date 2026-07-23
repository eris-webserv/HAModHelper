using UnityEngine;

namespace HAModHelper.GamePlugin.Core;

internal class MainThreadDispatcher : MonoBehaviour
{
    public MainThreadDispatcher(IntPtr ptr) : base(ptr) { }

    static readonly Queue<Action> queue = new();

    public static void Enqueue(Action action)
    {
        lock (queue) queue.Enqueue(action);
    }

    void Update()
    {
        while (true)
        {
            Action action;
            lock (queue)
            {
                if (queue.Count == 0) return;
                action = queue.Dequeue();
            }

            try
            {
                action();
            }
            catch (Exception e)
            {
                HAMHLog.Error($"[HAMH] Dispatched action threw: {e}");
            }
        }
    }
}
