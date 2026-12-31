using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using PhotoBoothPro.Models;

namespace PhotoBoothPro.Core
{
    public class SessionManager
    {
        private static SessionManager _instance;
        public static SessionManager Instance
        {
            get
            {
                if (_instance == null) _instance = new SessionManager();
                return _instance;
            }
        }

        private readonly string _storageFile;
        public ObservableCollection<GuestRecord> Guests { get; private set; }

        private SessionManager()
        {
            _storageFile = Path.Combine(ConfigManager.Current.CaptureFolder, "session_guests.json");
            Guests = new ObservableCollection<GuestRecord>();
            LoadSession();
        }

        public void LoadSession()
        {
            Guests.Clear();
            try
            {
                if (File.Exists(_storageFile))
                {
                    string json = File.ReadAllText(_storageFile);
                    var list = JsonConvert.DeserializeObject<List<GuestRecord>>(json);
                    if (list != null)
                    {
                        foreach (var item in list)
                        {
                            Guests.Add(item);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error loading session guests: " + ex.Message);
            }
        }

        public void SaveSession()
        {
            try
            {
                string json = JsonConvert.SerializeObject(Guests.ToList(), Formatting.Indented);
                File.WriteAllText(_storageFile, json);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error saving session guests: " + ex.Message);
            }
        }

        public void AddOrUpdateGuest(GuestRecord guest)
        {
            var existing = Guests.FirstOrDefault(g => g.Id == guest.Id);
            if (existing != null)
            {
                int index = Guests.IndexOf(existing);
                Guests[index] = guest;
            }
            else
            {
                Guests.Insert(0, guest);
            }
            SaveSession();
        }

        public void MarkWhatsAppSent(string guestId)
        {
            var guest = Guests.FirstOrDefault(g => g.Id == guestId);
            if (guest != null)
            {
                guest.IsSentWhatsApp = true;
                guest.SentTimestamp = DateTime.Now;
                SaveSession();
            }
        }

        public void IncrementPrintCount(string guestId)
        {
            var guest = Guests.FirstOrDefault(g => g.Id == guestId);
            if (guest != null)
            {
                guest.PrintCount++;
                SaveSession();
            }
        }
    }
}
