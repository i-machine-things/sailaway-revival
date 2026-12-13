using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace SailawayRevival
{
    // "Keep server running in the background" row, built into
    // OptionsPanel.cs's own Server tab. Calls the stand-in server's
    // persistent.pl directly (outside the game's own networking, same as
    // mod/Waves.cs) so the idle-exit watchdog's PERSISTENT flag flips
    // instantly - no restart, no repatch.
    //
    // Network calls run on background tasks and only ever write to plain
    // fields; Unity API calls (SetIsOnWithoutNotify, the status text) only
    // ever happen on the main thread via Tick(), mirroring Waves.cs's thread
    // discipline - Unity throws if a MonoBehaviour/GameObject is touched
    // off-thread.
    public static class PersistentToggle
    {
        static Toggle toggle;
        static Text status;
        static string baseUrl;

        // Requests run one at a time, in the order they were made: two
        // independent tasks could reach the server in either order, so a
        // quick on-then-off could end up saved as on (CodeRabbit, PR #12).
        static readonly object chainLock = new object();
        static Task chain = Task.FromResult(0);
        static int latest; // id of the newest request; only its outcome reaches the switch

        // Written by the request chain, applied to the UI by Tick().
        static readonly object stateLock = new object();
        static bool pending;
        static int pendingId;
        static bool? pendingValue;
        static string pendingError;
        static bool? confirmed; // last value the server reported, null until one arrives

        // Built via OptionsPanel.CreateToggle (a plain UnityEngine.UI.Toggle,
        // not a cloned native UIButton - see that method's comment for why).
        // The status line is created after the row so it sits under the
        // switch, and stays hidden unless a request fails.
        public static void BuildRow(Transform parent, Func<Transform, string, bool, UnityEngine.Events.UnityAction<bool>, GameObject> createToggle, Func<Transform, Text> createStatus)
        {
            var row = createToggle(parent, "Keep server running in the background", false, OnToggled);
            toggle = row.GetComponentInChildren<Toggle>();
            status = createStatus(parent);
            status.gameObject.SetActive(false);
        }

        // OptionsPanel.Show calls this every time Options opens, so a read or
        // a click that failed earlier is corrected rather than left showing.
        public static void Refresh()
        {
            Enqueue(null);
        }

        public static void Tick()
        {
            if (toggle == null)
            {
                return;
            }
            bool? value;
            string error;
            lock (stateLock)
            {
                if (!pending)
                {
                    return;
                }
                pending = false;
                // A click since this answer arrived queued a newer request:
                // drop the older answer rather than flip the switch back
                // while that request runs (CodeRabbit, PR #12).
                if (pendingId != latest)
                {
                    return;
                }
                value = pendingValue;
                error = pendingError;
            }
            if (value.HasValue)
            {
                toggle.SetIsOnWithoutNotify(value.Value);
            }
            status.text = error ?? "";
            status.gameObject.SetActive(error != null);
        }

        static void OnToggled(bool value)
        {
            Enqueue("value=" + (value ? "1" : "0"));
        }

        static void Enqueue(string query)
        {
            lock (chainLock)
            {
                int id = ++latest;
                chain = chain.ContinueWith(_ => Request(query, id), TaskScheduler.Default);
            }
        }

        static void Request(string query, int id)
        {
            bool? reported = null;
            string error = null;
            try
            {
                string url = BaseUrl() + "persistent.pl" + (query != null ? "?" + query : "");
                using (var client = new WebClient())
                {
                    string json = client.DownloadString(url);
                    var m = Regex.Match(json, "\"persistent\"\\s*:\\s*(true|false)");
                    if (m.Success)
                    {
                        reported = m.Groups[1].Value == "true";
                    }
                    if (!m.Success)
                    {
                        error = "Unexpected answer from the stand-in server.";
                    }
                    // The server answers with the value still in force plus
                    // "error" when it couldn't save the new one.
                    else if (Regex.IsMatch(json, "\"error\"\\s*:"))
                    {
                        error = "The stand-in server couldn't save this setting.";
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("PersistentToggle: request failed: " + e.Message);
                error = "Couldn't reach the stand-in server. Reopen Options to try again.";
            }
            lock (stateLock)
            {
                if (reported.HasValue)
                {
                    confirmed = reported;
                }
                // A newer request is queued and will report instead, so an
                // older answer never flips the switch back in between.
                if (id != Volatile.Read(ref latest))
                {
                    return;
                }
                // On failure, show the last value the server confirmed, never
                // the unconfirmed click. Unknown (no answer yet) leaves the
                // switch as it is, with the error explaining why.
                pendingValue = reported ?? confirmed;
                pendingError = error;
                pendingId = id;
                pending = true;
            }
        }

        // Reads the port install.sh picked (same file the Python server
        // itself reads); the patched game talks to 127.0.0.1 on that port.
        static string BaseUrl()
        {
            if (baseUrl != null)
            {
                return baseUrl;
            }
            int port = 47652;
            try
            {
                string configDir = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
                if (string.IsNullOrEmpty(configDir))
                {
                    configDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
                }
                string path = Path.Combine(configDir, "sailaway-revival", "config.toml");
                var m = Regex.Match(File.ReadAllText(path), @"^port\s*=\s*(\d+)", RegexOptions.Multiline);
                if (m.Success)
                {
                    port = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("PersistentToggle: could not read config.toml, defaulting to port " + port + ": " + e.Message);
            }
            baseUrl = "http://127.0.0.1:" + port + "/sw/";
            return baseUrl;
        }
    }
}
