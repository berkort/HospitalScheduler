using System;
using System.Windows.Forms;
using HospitalScheduler.UI;

namespace HospitalScheduler;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new HospitalForm());
    }
}
