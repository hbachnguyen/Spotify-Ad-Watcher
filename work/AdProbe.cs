using System;
using System.Reflection;
using System.Threading;
using Windows.Media.Control;
class AdProbe { static void Main(){for(int i=0;i<2;i++){Console.WriteLine(Playback.ReadMotion().GetAwaiter().GetResult());var s=(GlobalSystemMediaTransportControlsSession)typeof(Playback).GetField("spotify",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);if(s==null)return;var op=s.TryGetMediaPropertiesAsync();while(op.Status==Windows.Foundation.AsyncStatus.Started)Thread.Sleep(20);var m=op.GetResults();var c=s.GetPlaybackInfo().Controls;Console.WriteLine("title=["+m.Title+"] artist=["+m.Artist+"] subtitle=["+m.Subtitle+"] album=["+m.AlbumTitle+"] next="+c.IsNextEnabled+" prev="+c.IsPreviousEnabled+" seek="+c.IsPlaybackPositionEnabled);Thread.Sleep(150);}}}
