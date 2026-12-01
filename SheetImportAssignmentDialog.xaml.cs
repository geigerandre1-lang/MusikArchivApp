using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using MusikArchivApp.Data;
using MusikArchivApp.Models;

namespace MusikArchivApp
{
    public partial class SheetImportAssignmentDialog : Window
    {
        private readonly Piece piece;
        private readonly string sourceFilePath;
        private readonly ObservableCollection<InstrumentImportOption> instrumentOptions = new();
        private readonly List<InstrumentImportOption> group1 = new();
        private readonly List<InstrumentImportOption> group2 = new();
        private readonly List<InstrumentImportOption> group3 = new();
        private readonly List<InstrumentImportOption> group4 = new();
        private readonly List<InstrumentImportOption> unassigned = new();
        private bool suppressMutualExclusion;

        public bool Saved { get; private set; }
        public IReadOnlyList<SheetImportTarget> Targets { get; private set; } = new List<SheetImportTarget>();

        public SheetImportAssignmentDialog(
            Piece piece,
            string sourceFilePath,
            IReadOnlyList<Instrument> instruments,
            IReadOnlyDictionary<string, int> groupAssignments,
            IReadOnlyCollection<long>? preferredInstrumentIds = null)
        {
            this.piece = piece;
            this.sourceFilePath = sourceFilePath;
            InitializeComponent();

            SourceFileText.Text = sourceFilePath;
            var preferred = preferredInstrumentIds?.ToHashSet() ?? new HashSet<long>();

            foreach (var instrument in instruments.OrderBy(i => i.Name))
            {
                var option = new InstrumentImportOption(instrument)
                {
                    IsPreferred = preferred.Contains(instrument.Id)
                };
                option.PropertyChanged += (_, _) =>
                {
                    if (!suppressMutualExclusion)
                    {
                        UpdatePreview();
                    }
                };
                instrumentOptions.Add(option);

                if (groupAssignments.TryGetValue(instrument.Name, out var groupId))
                {
                    switch (groupId)
                    {
                        case 1: group1.Add(option); break;
                        case 2: group2.Add(option); break;
                        case 3: group3.Add(option); break;
                        case 4: group4.Add(option); break;
                        default: unassigned.Add(option); break;
                    }
                }
                else
                {
                    unassigned.Add(option);
                }
            }

            InstrumentsGroup1List.ItemsSource = group1;
            InstrumentsGroup2List.ItemsSource = group2;
            InstrumentsGroup3List.ItemsSource = group3;
            InstrumentsGroup4List.ItemsSource = group4;
            UnassignedInstrumentsList.ItemsSource = unassigned;
            UnassignedPanel.Visibility = unassigned.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            UpdatePreview();
        }

        private void GeneralCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (suppressMutualExclusion)
            {
                return;
            }

            if (GeneralCheckBox.IsChecked == true)
            {
                suppressMutualExclusion = true;
                foreach (var option in instrumentOptions)
                {
                    option.IsSelected = false;
                }

                suppressMutualExclusion = false;
            }

            UpdatePreview();
        }

        private void InstrumentCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (suppressMutualExclusion)
            {
                return;
            }

            if (instrumentOptions.Any(o => o.IsSelected))
            {
                suppressMutualExclusion = true;
                GeneralCheckBox.IsChecked = false;
                suppressMutualExclusion = false;
            }

            UpdatePreview();
        }

        private void ToggleAllInstruments_Click(object sender, RoutedEventArgs e)
        {
            bool anySelected = instrumentOptions.Any(o => o.IsSelected);
            suppressMutualExclusion = true;
            foreach (var option in instrumentOptions)
            {
                option.IsSelected = !anySelected;
            }

            GeneralCheckBox.IsChecked = false;
            suppressMutualExclusion = false;
            UpdatePreview();
        }

        private void ToggleGroup1_Click(object sender, RoutedEventArgs e) => ToggleGroup(group1);

        private void ToggleGroup2_Click(object sender, RoutedEventArgs e) => ToggleGroup(group2);

        private void ToggleGroup3_Click(object sender, RoutedEventArgs e) => ToggleGroup(group3);

        private void ToggleGroup4_Click(object sender, RoutedEventArgs e) => ToggleGroup(group4);

        private void ToggleGroup(IReadOnlyList<InstrumentImportOption> group)
        {
            if (group.Count == 0)
            {
                return;
            }

            bool anySelected = group.Any(o => o.IsSelected);
            suppressMutualExclusion = true;
            foreach (var option in group)
            {
                option.IsSelected = !anySelected;
            }

            if (group.Any(o => o.IsSelected))
            {
                GeneralCheckBox.IsChecked = false;
            }

            suppressMutualExclusion = false;
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            var extension = Path.GetExtension(sourceFilePath);
            var targets = BuildTargets(extension);
            PreviewText.Text = targets.Count == 0
                ? "Bitte mindestens eine Option wählen."
                : string.Join("\n", targets.Select(t => t.FileName));
        }

        private List<SheetImportTarget> BuildTargets(string extension)
        {
            var targets = new List<SheetImportTarget>();

            if (GeneralCheckBox.IsChecked == true)
            {
                targets.Add(new SheetImportTarget
                {
                    FileName = SheetMusicPaths.GenerateFileName(piece, "Gesamt", extension),
                    InstrumentId = null,
                    InstrumentGroupId = null,
                    InstrumentName = null,
                    LinkedInstrumentIds = new List<long>()
                });
                return targets;
            }

            var selected = instrumentOptions
                .Where(o => o.IsSelected)
                .OrderBy(o => o.Instrument.Name)
                .ToList();

            if (selected.Count == 0)
            {
                return targets;
            }

            // One instrument → single part. Multiple → one combined Doppelnote sheet.
            if (selected.Count == 1)
            {
                var option = selected[0];
                targets.Add(new SheetImportTarget
                {
                    FileName = SheetMusicPaths.GenerateFileName(piece, option.Instrument.Name, extension),
                    InstrumentId = option.Instrument.Id,
                    InstrumentGroupId = null,
                    InstrumentName = option.Instrument.Name,
                    LinkedInstrumentIds = new List<long> { option.Instrument.Id }
                });
                return targets;
            }

            var combinedLabel = string.Join(" + ", selected.Select(o => o.Instrument.Name));
            // Sanitize each name, then join with '+' so Doppelnoten stay readable in the filename.
            var combinedSuffix = string.Join("+", selected.Select(o =>
                SheetMusicPaths.SanitizeFileNamePart(o.Instrument.Name, o.Instrument.Name)));
            targets.Add(new SheetImportTarget
            {
                FileName = SheetMusicPaths.GenerateFileName(piece, combinedSuffix, extension),
                InstrumentId = null,
                InstrumentGroupId = null,
                InstrumentName = combinedLabel,
                LinkedInstrumentIds = selected.Select(o => o.Instrument.Id).ToList()
            });

            return targets;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var extension = Path.GetExtension(sourceFilePath);
            var targets = BuildTargets(extension);
            if (targets.Count == 0)
            {
                UiMessage.Show("Bitte mindestens ein Instrument oder „Allgemein / Gesamt“ wählen.", "Hinweis",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Targets = targets;
            Saved = true;
            DialogResult = true;
            Close();
        }
    }

    public class InstrumentImportOption : INotifyPropertyChanged
    {
        private bool isSelected;

        public InstrumentImportOption(Instrument instrument)
        {
            Instrument = instrument;
        }

        public Instrument Instrument { get; }
        public string Name => Instrument.Name;
        public bool IsPreferred { get; set; }

        public bool IsSelected
        {
            get => isSelected;
            set
            {
                if (isSelected == value)
                {
                    return;
                }

                isSelected = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public class SheetImportTarget
    {
        public string FileName { get; init; } = string.Empty;
        public long? InstrumentId { get; init; }
        public int? InstrumentGroupId { get; init; }
        public string? InstrumentName { get; init; }
        public IReadOnlyList<long> LinkedInstrumentIds { get; init; } = new List<long>();
    }
}
