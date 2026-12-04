using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace LabsyncMaster
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            MasterEnv.Load();

            if (MasterUpdater.IsSelfUpdateMode(args))
            {
                MasterUpdater.RunSelfUpdateFromArgs(args);
                return;
            }

            bool created;
            using (var mutex = new Mutex(true, @"Local\LABSYNC-MASTER-PC", out created))
            {
                if (!created)
                {
                    MessageBox.Show("LABSYNC Master PC is already running.", "LABSYNC Master PC",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                while (true)
                {
                    MasterSession session;
                    using (var login = new MasterLoginForm())
                    {
                        if (login.ShowDialog() != DialogResult.OK || login.Session == null)
                        {
                            return;
                        }
                        session = login.Session;
                    }

                    var form = new MasterForm(session);
                    Application.Run(form);

                    if (!form.SignOutRequested)
                    {
                        return;
                    }
                }
            }
        }
    }
}
