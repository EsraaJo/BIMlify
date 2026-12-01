using System;
using Microsoft.Win32;
using System.Windows.Forms;

namespace BIMlify
{
    public static class TrialGate
    {
        private const int TrialDays = 15;
        private const string RegistryPath = @"Software\BIMlify\Trial";
        private const string StartValueName = "FirstRunUtcTicks";
        private const string LastSeenValueName = "LastSeenUtcTicks";

        public static bool IsAllowed()
        {
            try
            {
                DateTime now = DateTime.UtcNow;
                DateTime start;
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryPath, true))
                {
                    if (key == null) return ShowExpired("Trial data could not be stored for this Windows user.");
                    object storedStart = key.GetValue(StartValueName);
                    if (storedStart == null)
                    {
                        start = now;
                        key.SetValue(StartValueName, start.Ticks, RegistryValueKind.QWord);
                        key.SetValue(LastSeenValueName, now.Ticks, RegistryValueKind.QWord);
                    }
                    else
                    {
                        long startTicks;
                        if (!TryReadTicks(storedStart, out startTicks))
                            return ShowExpired("Trial information is invalid. Reset the local trial or contact BIMlify.");

                        start = new DateTime(startTicks, DateTimeKind.Utc);
                        object storedLastSeen = key.GetValue(LastSeenValueName);
                        long lastSeenTicks = 0L;
                        bool hasLastSeen = storedLastSeen != null && TryReadTicks(storedLastSeen, out lastSeenTicks);
                        if (hasLastSeen && now.Ticks < lastSeenTicks - TimeSpan.FromMinutes(5).Ticks)
                            return ShowExpired("The system clock moved backwards during the trial.");

                        key.SetValue(LastSeenValueName,
                            Math.Max(now.Ticks, hasLastSeen ? lastSeenTicks : 0L), RegistryValueKind.QWord);
                    }
                }

                if (now < start.AddMinutes(-5)) return ShowExpired("The system clock moved backwards during the trial.");
                if (now >= start.AddDays(TrialDays)) return ShowExpired("The 15-day trial has ended. Contact BIMlify for access.");
                return true;
            }
            catch
            {
                return ShowExpired("Trial information could not be verified.");
            }
        }

        private static bool TryReadTicks(object value, out long ticks)
        {
            return long.TryParse(Convert.ToString(value), out ticks) && ticks > 0 && ticks <= DateTime.MaxValue.Ticks;
        }

        private static bool ShowExpired(string reason)
        {
            MessageBox.Show(reason, "BIMlify 15-Day Trial", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
    }
}
