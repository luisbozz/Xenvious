using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Xenvious
{
    // Part of MainWindow: where the option cards of the edit pages put their groups (Controls/EntityOptionsCard.cs), their pages for the search and jumps.
    public partial class MainWindow
    {
        private readonly Dictionary<EntityOptionsCard, (TabItem Page, Button Sub)> _optionPages = new Dictionary<EntityOptionsCard, (TabItem, Button)>();

        private void InitEntityOptions()
        {
            Page(VehOptions, PageVehicle);
            Page(PedOptions, PageActor);
            Page(ZoneOptions, PageZone);
            Page(ObjOptions, PageInnerCaptureObjects, BtnCaptureObjects);
            Page(GotoOptions, PageInnerMissionGoto, BtnSectionGoto);
            Page(PropOptions, PageInnerNormalProps, BtnNormalProps);
            Page(DPropOptions, PageInnerDynamicProps, BtnDynamicProps);
            Page(RaceOptions, PageInnerRaceGeneral, BtnRaceGeneral);
            Page(JobOptions, PageInnerMissionGeneral, BtnMissionGeneral);
            Page(InteriorOptions, PageInnerMissionIPL, BtnMissionInterior);

            // Where the option groups go on the pages with the shared layout (MainWindow.PageLayout.cs).
            PrepareVehiclePage();
            PreparePropPages();
            PrepareOtherPages();
            foreach (var card in _optionPages.Keys)
                card.Mount();
            ArrangeVehiclePage();
            ArrangePropPages();
            ArrangeOtherPages();

            // The map icon and "hide map icon" move from the look card to the map icon card, next to the blip colour.
            if (ddvehicon.Parent is FrameworkElement iconCell && iconCell.Parent is Grid iconRow)
            {
                iconRow.Margin = new Thickness(0, 0, 0, 10);
                VehOptions.AddFixed("vo_g_blip", iconRow, VehicleIconSummary);
            }
            var hide = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            VehOptions.AddFixed("vo_g_blip", hide);
            if (cb_veh_blipoff.Parent is Panel blipRow)
                blipRow.Children.Remove(cb_veh_blipoff);
            hide.Children.Add(cb_veh_blipoff);
        }

        private string VehicleIconSummary()
        {
            if (cb_veh_blipoff.IsChecked == true)
                return TranslateOr("blip_off", "Hide map icon");
            return ddvehicon.SelectedIndex > 0 ? TranslateOr("icon", "Icon") + " " + ((ddvehicon.SelectedItem as ComboBoxItem)?.Content ?? "") : null;
        }

        private void Page(EntityOptionsCard card, TabItem page, Button sub = null)
        {
            _optionPages[card] = (page, sub);
            card.OpenPage = () => OpenEditNavPage(page, sub);
        }

        private EditNavEntry OptionEntry(EntityOptionsCard card)
        {
            var (page, sub) = _optionPages[card];
            return EditNav.FirstOrDefault(e => e.Page == page || e.Subs.Any(s => s.Page == page || (sub != null && s.Button == sub)));
        }

        /// <summary>The option cards' groups and options for the side list search: title, page path, how to open it.</summary>
        private IEnumerable<(string Title, string Path, Action Open)> OptionSearchEntries()
        {
            foreach (var card in _optionPages.Keys)
            {
                var entry = OptionEntry(card);
                if (entry == null || !EditNavFits(entry))
                    continue;
                var (page, button) = _optionPages[card];
                var sub = entry.Subs.FirstOrDefault(s => s.Page == page || (button != null && s.Button == button));
                if (sub?.Button != null && sub.Button.Visibility != Visibility.Visible)
                    continue;
                string name = TranslateOr(entry.Key, entry.Fallback);
                string path = sub != null && SubLabel(sub) != name ? name + "  ›  " + SubLabel(sub) : name;
                foreach (var (title, key) in card.SearchItems())
                {
                    string group = card.SectionTitle(key);
                    var c = card;
                    string k = key;
                    yield return (title, title == group ? path : path + "  ›  " + group, () => ShowOption(c, k));
                }
            }
        }
    }
}
