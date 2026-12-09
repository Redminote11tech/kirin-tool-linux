// Licensed to Kethily Daniel & NDXCode under one or more agreements.
// Kethily Daniel & NDXCode licenses this file to you under the Business Source License 1.1.
// See the LICENSE file in the project root for more information.

/*
 * Copyright (c) 2026 Kethily Daniel & NDXCode. All rights reserved.
 * 
 * Use of this software is governed by the Business Source License included 
 * in the LICENSE file and at www.mariadb.com/bsl11.
 * 
 * Change Date: Four years from the date each version of the Licensed Work 
 * is first publicly distributed.
 * 
 * On the Change Date, in accordance with the Business Source License, 
 * use of this software will be governed by the GNU General Public License v3.0 
 * or later (GPL-3.0-or-later).
 * 
 * Contact Information: https://kirintool.cfd
 */

using Avalonia;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Kirin_Tool.Models;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;

namespace Kirin_Tool.UI
{
    public partial class ProcessDialogUapp : Window, INotifyPropertyChanged
    {
        private string _overallStatusText;
        private double _overallProgress;
        private string _currentOperationText;
        private bool _canCancel = true;
        private bool _showCloseButton = false;
        private CancellationTokenSource _cancellationTokenSource;

        public ObservableCollection<FlashPartitionItem> PartitionItems { get; }
        public bool IsUsbUpdateMode { get; set; } = false;

        public event EventHandler RequestClose;

        public string OverallStatusText
        {
            get => _overallStatusText;
            set
            {
                _overallStatusText = value;
                OnPropertyChanged(nameof(OverallStatusText));
            }
        }

        public double OverallProgress
        {
            get => _overallProgress;
            set
            {
                _overallProgress = value;
                OnPropertyChanged(nameof(OverallProgress));
            }
        }

        public string CurrentOperationText
        {
            get => _currentOperationText;
            set
            {
                _currentOperationText = value;
                OnPropertyChanged(nameof(CurrentOperationText));
            }
        }

        public bool CanCancel
        {
            get => _canCancel;
            set
            {
                _canCancel = value;
                OnPropertyChanged(nameof(CanCancel));
            }
        }

        public bool ShowCloseButton
        {
            get => _showCloseButton;
            set
            {
                _showCloseButton = value;
                OnPropertyChanged(nameof(ShowCloseButton));
            }
        }

        public ProcessDialogUapp(List<PartitionInfo> selectedPartitions, CancellationTokenSource cancellationTokenSource)
        {
            InitializeComponent();

            _cancellationTokenSource = cancellationTokenSource;

            PartitionItems = new ObservableCollection<FlashPartitionItem>();

            foreach (var partition in selectedPartitions)
            {
                PartitionItems.Add(new FlashPartitionItem(partition));
            }

            OverallStatusText = $"Ready to flash {PartitionItems.Count} partitions";
            CurrentOperationText = "Waiting to start...";
            DataContext = this;
        }

        public ProcessDialogUapp(List<(PartitionInfo Partition, string Source)> partitionsWithSources, CancellationTokenSource cancellationTokenSource)
        {
            InitializeComponent();

            _cancellationTokenSource = cancellationTokenSource;

            PartitionItems = new ObservableCollection<FlashPartitionItem>();

            foreach (var (partition, source) in partitionsWithSources)
            {
                PartitionItems.Add(new FlashPartitionItem(partition, source));
            }

            OverallStatusText = $"Ready to flash {PartitionItems.Count} partitions";
            CurrentOperationText = "Waiting to start...";
            DataContext = this;
        }

        // Reuse the flashing row template for offline extraction, with operation-specific wording.
        public void ConfigureExtraction()
        {
            Title = "Extracting UPDATE.APP Partitions";
            OverallStatusText = $"Ready to extract {PartitionItems.Count} partitions";
            CurrentOperationText = "Preparing extraction…";
            Closing += (_, e) =>
            {
                if (!ShowCloseButton)
                {
                    e.Cancel = true;
                    _cancellationTokenSource.Cancel();
                    CanCancel = false;
                    CurrentOperationText = "Cancelling extraction and cleaning up…";
                }
            };
        }

        // Called on the UI thread. Index identifies duplicate partition names correctly.
        public void UpdateExtractionPartition(int index, string state, double progress, double overall)
        {
            if (index < 0 || index >= PartitionItems.Count) return;
            var item = PartitionItems[index];
            if (!item.IsCompleted)
            {
                if (state == "Extracting")
                {
                    item.BeginOperation();
                    item.ProgressValue = progress;
                    item.UpdateStatus($"Extracting {progress:F0}%");
                    item.RefreshOperationBrushes();
                }
                else
                {
                    item.Complete(state == "Extracted", state);
                    item.StatusText = state;
                }
            }
            ScrollToPartition(item);
            OverallProgress = overall;
            OverallStatusText = $"Extracted {PartitionItems.Count(p => p.IsSuccess)}/{PartitionItems.Count} partitions";
            CurrentOperationText = $"{state}: {item.Name}";
        }

        public void FinishExtraction(string message, bool success)
        {
            foreach (var item in PartitionItems)
            {
                item.StopTracking();
                if (!item.IsCompleted) item.StatusText = "Not extracted";
            }
            CanCancel = false;
            ShowCloseButton = true;
            if (success) OverallProgress = 100;
            OverallStatusText = $"Extracted {PartitionItems.Count(p => p.IsSuccess)}/{PartitionItems.Count} partitions";
            CurrentOperationText = message;
        }

        public void UpdateCurrentPartitionByIndex(int index, string status, double progress)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (index >= 0 && index < PartitionItems.Count)
                {
                    var item = PartitionItems[index];
                    item.StatusText = status;
                    item.ProgressValue = progress;
                    item.UpdateStatus(status);

                    ScrollToPartition(item);
                }

                if (IsUsbUpdateMode)
                {
                    OverallProgress = progress;
                }
                else
                {
                    var totalProgress = PartitionItems.Count == 0
                        ? 0
                        : PartitionItems.Sum(p => p.ProgressValue) / PartitionItems.Count;
                    OverallProgress = totalProgress;
                }

                OverallStatusText = $"Processing partition {index + 1}/{PartitionItems.Count}...";
                CurrentOperationText = $"Flashing: {status}";
            });
        }

        public void CompletePartitionByIndex(int index, bool success, string message = null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (index >= 0 && index < PartitionItems.Count)
                {
                    var item = PartitionItems[index];
                    item.Complete(success, message);
                }

                var completedItems = PartitionItems.Count(p => p.IsCompleted);
                OverallStatusText = $"Completed {completedItems}/{PartitionItems.Count} partitions";
            });
        }


        public void SetOverallStatus(string status)
        {
            Dispatcher.UIThread.Post(() =>
            {
                OverallStatusText = status;
            });
        }

        public void UpdateCurrentOperation(string operation)
        {
            Dispatcher.UIThread.Post(() =>
            {
                CurrentOperationText = operation;
            });
        }

        public void ReplacePartitions(List<(PartitionInfo Partition, string Source)> newPartitions)
        {
            Dispatcher.UIThread.Post(() =>
            {
                foreach (var existing in PartitionItems)
                {
                    existing.StopTracking();
                }
                PartitionItems.Clear();
                foreach (var (partition, source) in newPartitions)
                {
                    PartitionItems.Add(new FlashPartitionItem(partition, source));
                }
                OverallStatusText = $"Ready to flash {PartitionItems.Count} partitions";
            });
        }



        public void UpdateCurrentPartition(string partitionName, string status, double progress)
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = PartitionItems.FirstOrDefault(p => p.Name.Equals(partitionName, StringComparison.OrdinalIgnoreCase));
                if (item != null)
                {
                    item.StatusText = status;
                    item.ProgressValue = progress;
                    item.UpdateStatus(status);

                    ScrollToPartition(item);
                }

                var completedItems = PartitionItems.Count(p => p.ProgressValue >= 100);
                if (IsUsbUpdateMode)
                {
                    OverallProgress = progress;
                }
                else
                {
                    var totalProgress = PartitionItems.Count == 0
                        ? 0
                        : PartitionItems.Sum(p => p.ProgressValue) / PartitionItems.Count;
                    OverallProgress = totalProgress;
                }

                OverallStatusText = $"Processing {partitionName}... ({completedItems + 1}/{PartitionItems.Count})";
                CurrentOperationText = $"Flashing {partitionName}: {status}";
            });
        }

        public void CompletePartition(string partitionName, bool success, string message = null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = PartitionItems.FirstOrDefault(p => p.Name.Equals(partitionName, StringComparison.OrdinalIgnoreCase));
                if (item != null)
                {
                    item.Complete(success, message);
                }

                var completedItems = PartitionItems.Count(p => p.IsCompleted);
                OverallStatusText = $"Completed {completedItems}/{PartitionItems.Count} partitions";
            });
        }

        public void SetOverallComplete(bool success, string message)
        {
            Dispatcher.UIThread.Post(() =>
            {
                CanCancel = false;
                ShowCloseButton = true;

                var successCount = PartitionItems.Count(p => p.IsSuccess);
                var totalCount = PartitionItems.Count;

                OverallProgress = 100;

                if (success && successCount == totalCount)
                {
                    OverallStatusText = $"Successfully flashed all {totalCount} partitions!";
                    CurrentOperationText = message ?? "Flashing completed successfully.";
                }
                else
                {
                    OverallStatusText = $"Completed with {successCount}/{totalCount} successful";
                    CurrentOperationText = message ?? "Flashing completed with errors.";
                }
            });
        }

        private void ScrollToPartition(FlashPartitionItem item)
        {
            try
            {
                var index = PartitionItems.IndexOf(item);
                if (index < 0 || PartitionScrollViewer == null) return;

                // Preferred path: ask the ItemsControl for the realized container and use its
                // real (variable) height/position instead of extrapolating a fixed item height.
                if (PartitionItemsControl?.ContainerFromIndex(index) is Control container &&
                    container.Bounds.Height > 0)
                {
                    var topLeft = container.TranslatePoint(new Point(0, 0), PartitionScrollViewer);
                    if (topLeft.HasValue)
                    {
                        var viewportHeight = PartitionScrollViewer.Viewport.Height;
                        var itemTop = topLeft.Value.Y;
                        var itemBottom = itemTop + container.Bounds.Height;
                        const double margin = 8;

                        double delta = 0;
                        if (itemBottom > viewportHeight - margin)
                            delta = itemBottom - (viewportHeight - margin);
                        else if (itemTop < margin)
                            delta = itemTop - margin;

                        if (Math.Abs(delta) > 0.5)
                        {
                            var maxOffset = Math.Max(0, PartitionScrollViewer.Extent.Height - viewportHeight);
                            var newY = Math.Clamp(PartitionScrollViewer.Offset.Y + delta, 0, maxOffset);
                            PartitionScrollViewer.Offset = new Vector(PartitionScrollViewer.Offset.X, newY);
                        }
                        return;
                    }
                }

                // Fallback: legacy fixed-height estimate (only when the container is not realized).
                var itemHeight = 60;
                var scrollPosition = index * itemHeight;
                PartitionScrollViewer.Offset = new Vector(PartitionScrollViewer.Offset.X, Math.Max(0, scrollPosition - 100));
            }
            catch (Exception ex)
            {
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                try { _cancellationTokenSource?.Cancel(); } catch (ObjectDisposedException) { }
                CanCancel = false;
                CurrentOperationText = "Cancelling operation and cleaning up...";


                Dispatcher.UIThread.Post(() =>
                {
                    foreach (var item in PartitionItems.Where(p => !p.IsCompleted))
                    {
                        if (item.ProgressValue > 0 && item.ProgressValue < 100)
                        {
                            item.StatusText = "Cancelling...";
                        }
                    }
                });
            }
            catch (Exception ex)
            {
            }
        }


        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                try { RequestClose?.Invoke(this, EventArgs.Empty); } catch { }

                if (this.IsLoaded)
                {
                    this.Close();
                }
            }
            catch (Exception ex)
            {
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
