using HideNSeek.Core;

namespace HideNSeek
{
    /// <summary>
    /// A character's look (graybox shapes, a rigged model, effects). Gets the pose every frame and animates itself;
    /// the rules never read it back, so any number of views (or none) can sit under a character.
    /// </summary>
    public interface ICharacterView
    {
        void Apply(in CharacterPose pose, float deltaTime);
    }
}
