using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// Клик по письму в ящике или в архиве на столе открывает его текст.
    /// </summary>
    public class LetterReader : MonoBehaviour, IClickable, IHoverTarget
    {
        public Mailbox mailbox;
        public DeskLetterArchive archive;
        public LetterWall wall;
        public Letter letter;

        public string HoverName => CanClick(null) ? "Прочитать письмо" : null;
        public Transform HighlightRoot => transform;

        public bool CanClick(Draggable held)
        {
            if (held != null) return false;
            if (wall != null) return wall.CanReadLetter(letter);
            if (archive != null) return archive.CanReadLetter(letter);
            return mailbox != null && mailbox.CanReadLetter(letter);
        }

        public void OnClicked(RaycastHit hit)
        {
            if (wall != null) wall.ReadLetter(letter);
            else if (archive != null) archive.ReadLetter(letter);
            else if (mailbox != null) mailbox.ReadLetter(letter);
        }
    }
}
