using System;
using System.Windows.Forms;
using Sony.Vegas;

public class EntryPoint
{
    public void FromVegas(Vegas vegas)
    {
        // 1. Find the currently selected audio/video event on the timeline
        TrackEvent selectedEvent = null;
        foreach (Track track in vegas.Project.Tracks)
        {
            foreach (TrackEvent ev in track.Events)
            {
                if (ev.Selected)
                {
                    selectedEvent = ev;
                    break;
                }
            }
            if (selectedEvent != null) break;
        }

        if (selectedEvent == null || selectedEvent.ActiveTake == null)
        {
            MessageBox.Show("Please click/select the audio clip that contains the embedded regions first.", "No Clip Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // 2. Read the embedded regions stored inside the audio file itself
        Media sourceMedia = selectedEvent.ActiveTake.Media;
        if (sourceMedia == null || sourceMedia.Regions.Count == 0)
        {
            MessageBox.Show("The selected audio clip does not contain any embedded media regions.", "No Media Regions Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // 3. Prompt the user to select an image or video file
        OpenFileDialog openFileDialog = new OpenFileDialog();
        openFileDialog.Title = "Select an Image or Video for the Audio's Regions";
        openFileDialog.Filter = "Media Files|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.mp4;*.mov;*.avi;*.wmv;*.mkv|All Files|*.*";

        if (openFileDialog.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        Media insertMedia = new Media(openFileDialog.FileName);
        if (!insertMedia.IsValid())
        {
            MessageBox.Show("The selected file is not a valid media file.", "Invalid Media", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        MediaStream videoStream = insertMedia.Streams.GetItemByMediaType(MediaType.Video, 0);
        if (videoStream == null)
        {
            MessageBox.Show("The selected file does not contain a video or image stream.", "No Video Stream", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // 4. Create a new video track at the top
        VideoTrack targetTrack = new VideoTrack(0, "Audio Region Media");
        vegas.Project.Tracks.Add(targetTrack);

        // Calculate the visible start/end boundaries of the audio event on the timeline
        Timecode eventStart = selectedEvent.Start;
        Timecode eventEnd = selectedEvent.End;
        Timecode takeOffset = selectedEvent.ActiveTake.Offset;

        // 5. Loop through every embedded region inside the audio file
        foreach (Region mediaRegion in sourceMedia.Regions)
        {
            // Convert the region's internal file timestamp to its actual timeline position
            Timecode timelinePos = eventStart + (mediaRegion.Position - takeOffset);
            Timecode regionLength = mediaRegion.Length;

            // Skip regions that fall completely outside the trimmed bounds of the clip on the timeline
            if (timelinePos + regionLength <= eventStart || timelinePos >= eventEnd)
            {
                continue;
            }

            // Trim the start/end if the clip was partially trimmed on the timeline
            if (timelinePos < eventStart)
            {
                Timecode diff = eventStart - timelinePos;
                timelinePos = eventStart;
                regionLength -= diff;
            }
            if (timelinePos + regionLength > eventEnd)
            {
                regionLength = eventEnd - timelinePos;
            }

            // Place the video/image at the exact region position and duration
            VideoEvent videoEvent = new VideoEvent(timelinePos, regionLength);
            targetTrack.Events.Add(videoEvent);

            Take take = new Take(videoStream);
            videoEvent.Takes.Add(take);
        }
    }
}
