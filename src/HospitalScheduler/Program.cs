using System;
using System.Windows.Forms;
using HospitalScheduler.UI;

namespace HospitalScheduler;

internal static class Program
{
    /// <summary>Hlavni vstupni bod aplikace (spusti hlavni okno bez automatickeho vypoctu).</summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new HospitalForm());
    }
}
