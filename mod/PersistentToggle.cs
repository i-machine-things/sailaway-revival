using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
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
    // Network calls run on a background Task and only ever write to plain
    // fields; Unity API calls (SetIsOnSilently) only ever happen on the
    // main thread via Tick(), mirroring Waves.cs's thread discipline -
    // Unity throws if a MonoBehaviour/GameObject is touched off-thread.
    public static class PersistentToggle
    {
        static Toggle toggle;
        static volatile bool fetching;
        static volatile bool pendingSync;
        static volatile bool pendingValue;
        static string baseUrl;

        // Built via OptionsPanel.CreateToggle (a plain UnityEngine.UI.Toggle,
        // not a cloned native UIButton - see that method's comment for why).
        public static void BuildRow(Transform parent, Func<Transform, string, bool, UnityEngine.Events.UnityAction<bool>, GameObject> createToggle)
        {
            var row = createToggle(parent, "Keep server running in the background", false, OnToggled);
            toggle = row.GetComponentInChildren<Toggle>();
            RequestRefresh();
        }

        public static void Tick()
        {
            ApplyPendingSync();
        }

        static void ApplyPendingSync()
        {
            if (pendingSync && toggle != null)
            {
                pendingSync = false;
                toggle.SetIsOnWithoutNotify(pendingValue);
            }
        }

        static void OnToggled(bool value)
        {
            Task.Run(() => Request("value=" + (value ? "1" : "0")));
        }

        static void RequestRefresh()
        {
            if (fetching)
            {
                return;
            }
            fetching = true;
            Task.Run(() => Request(null));
        }

        static void Request(string query)
        {
            try
            {
                string url = BaseUrl() + "persistent.pl" + (query != null ? "?" + query : "");
                using (var client = new WebClient())
                {
                    string json = client.DownloadString(url);
                    var m = Regex.Match(json, "\"persistent\"\\s*:\\s*(true|false)");
                    if (m.Success)
                    {
                        pendingValue = m.Groups[1].Value == "true";
                        pendingSync = true;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("PersistentToggle: request failed: " + e.Message);
            }
            finally
            {
                fetching = false;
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
