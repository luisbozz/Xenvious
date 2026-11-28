using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Xenvious.JSON;
using static Xenvious.GTA;
using static Xenvious.GTA.Offsets.Editor;

namespace Xenvious
{
    // Part of MainWindow: Zones page, and the area editors of zones, play areas and gang chase.
    public partial class MainWindow
    {
        public void GetZone()
        {
            int index = ddzoneno.SelectedIndex;
            ZoneOptions.Bind(() => ddzoneno.SelectedIndex);
            ZoneOptions.Refresh();

            Btnzonegetstart.IsEnabled = index < 0 ? false : true;
            Btnzonegetend.IsEnabled = index < 0 ? false : true;
            tbzonestartx.IsEnabled = index < 0 ? false : true;
            tbzonestarty.IsEnabled = index < 0 ? false : true;
            tbzonestartz.IsEnabled = index < 0 ? false : true;
            tbzoneendx.IsEnabled = index < 0 ? false : true;
            tbzoneendy.IsEnabled = index < 0 ? false : true;
            tbzoneendz.IsEnabled = index < 0 ? false : true;
            tbzonewidth.IsEnabled = index < 0 ? false : true;
            tbzoneheight.IsEnabled = index < 0 ? false : true;
            tbzoneznwd.IsEnabled = index < 0 ? false : true;
            tbzoneznwvd.IsEnabled = index < 0 ? false : true;
            tbzonezntp.IsEnabled = index < 0 ? false : true;
            ddzonevariation.IsEnabled = index < 0 ? false : true;
            ddzoneteam.IsEnabled = index < 0 ? false : true;
            tbzonerule.IsEnabled = index < 0 ? false : true;
            tbzonepriority.IsEnabled = index < 0 ? false : true;
            tbzoneznbs.IsEnabled = index < 0 ? false : true;
            tbzoneznbs2.IsEnabled = index < 0 ? false : true;
            tbzoneznbs3.IsEnabled = index < 0 ? false : true;

            if (m.IsProcOpen && index > -1)
            {
                if (!tbzonezntp.IsFocused) tbzonezntp.Text = new Global(GTA.Offsets.Editor.Zones.zntp + GTA.Offsets.Editor.Zones.NEXT * index).Get<int>().ToString();
                if (!tbzonestartx.IsFocused) tbzonestartx.Text = new Global(GTA.Offsets.Editor.Zones.vtox + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzonestarty.IsFocused) tbzonestarty.Text = new Global(GTA.Offsets.Editor.Zones.vtoy + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzonestartz.IsFocused) tbzonestartz.Text = new Global(GTA.Offsets.Editor.Zones.vtoz + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzoneendx.IsFocused) tbzoneendx.Text = new Global(GTA.Offsets.Editor.Zones.vldx + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzoneendy.IsFocused) tbzoneendy.Text = new Global(GTA.Offsets.Editor.Zones.vldy + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzoneendz.IsFocused) tbzoneendz.Text = new Global(GTA.Offsets.Editor.Zones.vldz + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzonewidth.IsFocused) tbzonewidth.Text = new Global(GTA.Offsets.Editor.Zones.znwid + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzoneheight.IsFocused) tbzoneheight.Text = new Global(GTA.Offsets.Editor.Zones.znhei + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzoneznwd.IsFocused) tbzoneznwd.Text = new Global(GTA.Offsets.Editor.Zones.znwd + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!tbzoneznwvd.IsFocused) tbzoneznwvd.Text = new Global(GTA.Offsets.Editor.Zones.znwvd + GTA.Offsets.Editor.Zones.NEXT * index).Get<float>().ToString();
                if (!ddzonevariation.IsFocused) ddzonevariation.SelectedIndex = new Global(GTA.Offsets.Editor.Zones.znatp + GTA.Offsets.Editor.Zones.NEXT * index).Get<int>();
                if (!tbzoneznbs.IsFocused) tbzoneznbs.Text = new Global(GTA.Offsets.Editor.Zones.znbs + GTA.Offsets.Editor.Zones.NEXT * index).Get<int>().ToString();
                if (!tbzoneznbs2.IsFocused) tbzoneznbs2.Text = new Global(GTA.Offsets.Editor.Zones.znbs2 + GTA.Offsets.Editor.Zones.NEXT * index).Get<int>().ToString();
                if (!tbzoneznbs3.IsFocused) tbzoneznbs3.Text = new Global(GTA.Offsets.Editor.Zones.znbs3 + GTA.Offsets.Editor.Zones.NEXT * index).Get<int>().ToString();

                if (!tbzonerule.IsFocused) tbzonerule.Text = new Global(GTA.Offsets.Editor.Zones.znpr + 1 * ddzoneteam.SelectedIndex + GTA.Offsets.Editor.Zones.NEXT * index).Get<int>().ToString();
                if (!tbzonepriority.IsFocused) tbzonepriority.Text = new Global(GTA.Offsets.Editor.Zones.znepr + 1 * ddzoneteam.SelectedIndex + GTA.Offsets.Editor.Zones.NEXT * index).Get<int>().ToString();
            }
            ShowZoneId(index);
            int type = index > -1 && m.IsProcOpen && GTA.Offsets.Editor.Zones.zntp != 0
                ? new Global(GTA.Offsets.Editor.Zones.zntp + GTA.Offsets.Editor.Zones.NEXT * index).Get<int>() : -1;
            ZoneTypeSettingsCard.Show(index, type);
        }

        private bool _zoneIdSync;
        private string _zoneIdShown;   // zone, its ID and the taken IDs the list was filled for

        // The Mission Creator gives every zone a fixed ID (zcid, 0-31): drop-off zones (PMCT_OJT_DOZ)
        // and play area bounds (PMCT_BNDS_INDEX) store it, not the zone's place in the list, so
        // deleting a zone does not shift them. The menu shows it as "Zone ID + 1". The creator looks
        // zones up through its own table of IDs, which it fills when the job loads.
        private void ShowZoneId(int index)
        {
            bool shown = index > -1 && m.IsProcOpen && Rules.PublicCreator && GTA.Offsets.Editor.Zones.zcid != 0;
            ZoneIdPanel.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (!shown || ddzoneid.IsDropDownOpen)
                return;

            int count = new Global(GTA.Offsets.Editor.Zones.number).Get<int>();
            var owner = new Dictionary<int, int>();
            for (int zone = 0; zone < count; zone++)
            {
                int id = new Global(GTA.Offsets.Editor.Zones.zcid + zone * GTA.Offsets.Editor.Zones.NEXT).Get<int>();
                if (id >= 0 && id < 32 && !owner.ContainsKey(id))
                    owner[id] = zone;
            }
            int own = new Global(GTA.Offsets.Editor.Zones.zcid + index * GTA.Offsets.Editor.Zones.NEXT).Get<int>();
            string shownKey = index + ":" + own + ":" + string.Join(",", owner.Select(p => p.Key + "=" + p.Value)) + ":" + LanguageCode;
            if (shownKey == _zoneIdShown)
                return;
            _zoneIdShown = shownKey;

            _zoneIdSync = true;
            ddzoneid.Items.Clear();
            for (int id = 0; id < 32; id++)
            {
                bool taken = owner.TryGetValue(id, out int zone) && zone != index;
                string text = string.Format(TranslateOr("zone_id_item", "{0} (creator: Zone {1})"), id, id + 1);
                if (taken)
                    text += " · " + string.Format(TranslateOr("zone_id_taken", "taken by zone {0}"), zone + 1);
                ddzoneid.Items.Add(new ComboBoxItem { Content = text, Tag = id, IsEnabled = !taken });
            }
            ddzoneid.SelectedIndex = own >= 0 && own < 32 ? own : -1;
            _zoneIdSync = false;
        }

        private void ddzoneid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int index = ddzoneno.SelectedIndex;
            if (_zoneIdSync || index < 0 || !m.IsProcOpen || GTA.Offsets.Editor.Zones.zcid == 0 || !(ddzoneid.SelectedItem is ComboBoxItem item))
                return;
            new Global(GTA.Offsets.Editor.Zones.zcid + index * GTA.Offsets.Editor.Zones.NEXT).SetInt((int)item.Tag);
        }

        private void Btnzonegetstart_Click(object sender, RoutedEventArgs e)
        {
            if (m.IsProcOpen)
            {
                var loc = Functions.Read.getlocation();

                tbzonestartx.Text = loc[0];
                tbzonestarty.Text = loc[1];
                tbzonestartz.Text = loc[2];
                zoneArea.StartPicked();
            }
        }

        private void Btnzonegetend_Click(object sender, RoutedEventArgs e)
        {
            if (m.IsProcOpen)
            {
                var loc = Functions.Read.getlocation();

                tbzoneendx.Text = loc[0];
                tbzoneendy.Text = loc[1];
                tbzoneendz.Text = loc[2];
                zoneArea.EndPicked();
            }
        }

        private void tbzonestartx_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.vtox + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzonestartx.Text);
        }

        private void tbzonestarty_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.vtoy + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzonestarty.Text);
        }

        private void tbzonestartz_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.vtoz + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzonestartz.Text);
        }

        private void tbzoneendx_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.vldx + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzoneendx.Text);
        }

        private void tbzoneendy_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.vldy + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzoneendy.Text);
        }

        private void tbzoneendz_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.vldz + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzoneendz.Text);
        }

        private void BtnzoneAdd_Click(object sender, RoutedEventArgs e)
        {
            if (m.IsProcOpen)
            {
                int zonenum = new Global(GTA.Offsets.Editor.Zones.number).Get<int>();
                if (zonenum < 32 && zonenum > -1)
                {
                    int new_index = zonenum + 1;

                    new Global(GTA.Offsets.Editor.Zones.number).SetInt(new_index);
                    ddzoneno.SelectedIndex = new_index - 1;
                }
            }
        }

        private void ddzoneno_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            GetZone();
            SelectActiveTextBox();
        }

        private void tbzonewidth_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.znwid + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzonewidth.Text);
        }

        private void tbzoneheight_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.znhei + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzoneheight.Text);
        }

        private void tbzoneznwd_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.znwd + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzoneznwd.Text);
        }

        private void tbzoneznwvd_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.znwvd + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetFloat(tbzoneznwvd.Text);
        }

        private void ddzonevariation_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.znatp + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetInt(ddzonevariation.SelectedIndex);
            ShowZoneShape();
        }

        // ----- Shape buttons: stand in for the hidden ddzonevariation -----

        private bool _zoneShapeSync;

        private void ZoneShape_Checked(object sender, RoutedEventArgs e)
        {
            if (_zoneShapeSync || !(sender is RadioButton button) || !int.TryParse(button.Tag as string, out int shape))
                return;
            ddzonevariation.SelectedIndex = shape;
        }

        private void InitAreaEditors()
        {
            zoneArea.Attach(tbzonestartx, tbzonestarty, tbzonestartz, tbzoneendx, tbzoneendy, tbzoneendz, tbzonewidth, tbzoneheight);
            // Gang chase trigger area: IS_ENTITY_IN_ANGLED_AREA(vGangTriggerPos1, vGangTriggerPos2, fGangTriggerWidth).
            gangArea.Attach(tbmissiongangv1locx, tbmissiongangv1locy, tbmissiongangv1locz, tbmissiongangv2locx, tbmissiongangv2locy, tbmissiongangv2locz, tbmissiongbaw);
        }

        private void ShowZoneShape()
        {
            if (rbzoneshape0 == null)
                return;
            if (ddzonevariation.SelectedIndex >= 0 && ddzonevariation.SelectedIndex <= 3)
                zoneArea.Kind = (AreaShape)ddzonevariation.SelectedIndex;
            _zoneShapeSync = true;
            var buttons = new[] { rbzoneshape0, rbzoneshape1, rbzoneshape2, rbzoneshape3 };
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].IsChecked = ddzonevariation.SelectedIndex == i;
            _zoneShapeSync = false;
        }

        private void tbzonezntp_TextChanged(object sender, TextChangedEventArgs e)
        {
            new Global((GTA.Offsets.Editor.Zones.zntp + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).SetInt(tbzonezntp.Text);
            ShowZoneType();
        }

        // ----- Zone type picker: names and help for the numbers in tbzonezntp -----

        private bool _zoneTypeSync;
        private string _zoneTypeLang;


        private SearchableCombo _zoneSearch;

        // Built again only when the language changed: replacing the source while the list opens
        // leaves the popup with the group headers but no items.
        private void FillZoneTypes()
        {
            string lang = TranslateOr("zt_name_0", "");
            if (_zoneSearch != null && lang == _zoneTypeLang)
                return;
            _zoneTypeLang = lang;
            if (_zoneSearch == null)
                _zoneSearch = new SearchableCombo(ddzonetype);
            _zoneTypeSync = true;
            _zoneSearch.SetItems(ZoneTypes.All.OrderBy(t => t.Id).Select(t => new SearchItem
            {
                Id = t.Id,
                Text = t.Id + "  " + TranslateOr("zt_name_" + t.Id, t.Name),
                Group = t.Group,
            }), ZoneTypes.Groups, g => TranslateOr("zt_grp_" + g, g));
            _zoneTypeSync = false;
            ShowZoneType();
        }

        private void ddzonetype_DropDownOpened(object sender, EventArgs e) => FillZoneTypes();

        private void ddzonetype_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_zoneTypeSync || _zoneSearch == null || _zoneSearch.Syncing || !(ddzonetype.SelectedItem is SearchItem item))
                return;
            // The number field writes the type into the zone, as if it was typed in.
            tbzonezntp.Text = item.Id.ToString(CultureInfo.InvariantCulture);
        }

        // Selects the type of the number field in the list and explains it; both value fields
        // get the name of what the type reads from them.
        private void ShowZoneType()
        {
            if (ddzonetype == null || lblzonetypeinfo == null)
                return;
            if (_zoneSearch == null)
            {
                FillZoneTypes();
                return;
            }

            bool known = int.TryParse(tbzonezntp.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id);
            var type = known ? ZoneTypes.Find(id) : null;

            _zoneSearch.Select(type?.Id ?? -1);

            if (type != null)
                lblzonetypeinfo.Text = TranslateOr("zt_desc_" + type.Id, type.Description);
            else if (known)
                lblzonetypeinfo.Text = string.Format(TranslateOr("zt_unknown", "Type {0} has no name in Rockstar's source or the Mission Creator; what it does is not known yet."), id);
            else
                lblzonetypeinfo.Text = TranslateOr("zt_pick", "Pick a zone type to see what it does.");

            lblzoneznwd.Text = type?.Value1Key != null ? TranslateOr(type.Value1Key, type.Value1Fallback) + " (znwd)" : "znwd";
            lblzoneznwvd.Text = type?.Value2Key != null ? TranslateOr(type.Value2Key, type.Value2Fallback) + " (znwvd)" : "znwvd";
        }

        private void BtnZoneDelete_Click(object sender, RoutedEventArgs e)
        {
            if (m.IsProcOpen)
            {
                int index = ddzoneno.SelectedIndex;
                int num = new Global(GTA.Offsets.Editor.Zones.number).Get<int>();

                if (index > -1)
                {
                    try
                    {
                        List<List<int>> valuesafterdeletedzone = new List<List<int>>();

                        // get props after deleted zone
                        for (int i = index; i < num - 1; i++)
                        {
                            List<int> temp = new List<int>();
                            for (int d = 0; d < GTA.Offsets.Editor.Zones.NEXT; d++)
                            {
                                int test = new Global(((GTA.Offsets.Editor.Zones.vtox - 1) + ((i + 1) * GTA.Offsets.Editor.Zones.NEXT) + d)).Get<int>();
                                temp.Add(test);
                            }

                            valuesafterdeletedzone.Add(temp);
                        }

                        // clear deleted zone values

                        for (int i = 0; i < GTA.Offsets.Editor.Zones.NEXT; i++)
                        {
                            long deletedzonebase = (GTA.Offsets.Editor.Zones.vtox - 1) + (index * GTA.Offsets.Editor.Zones.NEXT);
                            new Global(deletedzonebase + i).SetInt(GTA.Defaults.Zone[i]);
                        }

                        // lower zone number
                        if (num > 0)
                        {
                            new Global(GTA.Offsets.Editor.Zones.number).SetInt(num - 1);
                        }

                        for (int i = 0; i < valuesafterdeletedzone.Count(); i++)
                        {
                            for (int d = 0; d < valuesafterdeletedzone[i].Count(); d++)
                            {
                                long zonebase = (GTA.Offsets.Editor.Zones.vtox - 1) + ((index + i) * GTA.Offsets.Editor.Zones.NEXT);
                                new Global(zonebase + d).SetInt(valuesafterdeletedzone[i][d]);
                            }
                        }
                    }
                    catch (Exception)
                    {

                    }
                }
            }
        }

        private void ddzoneteam_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (m.IsProcOpen && ddzoneno.SelectedIndex > -1 && ddzoneteam.SelectedIndex > -1)
            {
                tbzonerule.Text = new Global((GTA.Offsets.Editor.Zones.znpr + 1 * ddzoneteam.SelectedIndex + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).Get<int>().ToString();
                tbzonepriority.Text = new Global((GTA.Offsets.Editor.Zones.znepr + 1 * ddzoneteam.SelectedIndex + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex)).Get<int>().ToString();
                SelectActiveTextBox();
            }
        }

        private void tbzonerule_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (IsValidInt(tbzonerule.Text))
                new Global(GTA.Offsets.Editor.Zones.znpr + 1 * ddzoneteam.SelectedIndex + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex).SetInt(tbzonerule.Text);
        }

        private void tbzonepriority_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (IsValidInt(tbzonepriority.Text))
                new Global(GTA.Offsets.Editor.Zones.znepr + 1 * ddzoneteam.SelectedIndex + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex).SetInt(tbzonepriority.Text);
        }

        private void tbzoneznbs_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (IsValidInt(tbzoneznbs.Text))
                new Global(GTA.Offsets.Editor.Zones.znbs + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex).SetInt(tbzoneznbs.Text);
        }

        private void tbzoneznbs2_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (IsValidInt(tbzoneznbs2.Text))
                new Global(GTA.Offsets.Editor.Zones.znbs2 + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex).SetInt(tbzoneznbs2.Text);
        }

        private void tbzoneznbs3_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (IsValidInt(tbzoneznbs3.Text))
                new Global(GTA.Offsets.Editor.Zones.znbs3 + GTA.Offsets.Editor.Zones.NEXT * ddzoneno.SelectedIndex).SetInt(tbzoneznbs3.Text);
        }

        private void ChangeZoneLocationXPlusMinus(object sender, KeyEventArgs e)
        {
            ChangeValuePlusMinus(sender, e, new Global(GTA.Offsets.Editor.Zones.number), GTA.Offsets.Editor.Zones.vtox, GTA.Offsets.Editor.Zones.NEXT);
            ChangeValuePlusMinus(sender, e, new Global(GTA.Offsets.Editor.Zones.number), GTA.Offsets.Editor.Zones.vldx, GTA.Offsets.Editor.Zones.NEXT);
        }

        private void ChangeZoneLocationYPlusMinus(object sender, KeyEventArgs e)
        {
            ChangeValuePlusMinus(sender, e, new Global(GTA.Offsets.Editor.Zones.number), GTA.Offsets.Editor.Zones.vtoy, GTA.Offsets.Editor.Zones.NEXT);
            ChangeValuePlusMinus(sender, e, new Global(GTA.Offsets.Editor.Zones.number), GTA.Offsets.Editor.Zones.vldy, GTA.Offsets.Editor.Zones.NEXT);
        }

        private void ChangeZoneLocationZPlusMinus(object sender, KeyEventArgs e)
        {
            ChangeValuePlusMinus(sender, e, new Global(GTA.Offsets.Editor.Zones.number), GTA.Offsets.Editor.Zones.vtoz, GTA.Offsets.Editor.Zones.NEXT);
            ChangeValuePlusMinus(sender, e, new Global(GTA.Offsets.Editor.Zones.number), GTA.Offsets.Editor.Zones.vldz, GTA.Offsets.Editor.Zones.NEXT);
        }
    }
}
