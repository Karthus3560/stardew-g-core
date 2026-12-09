namespace FearAndHunger
{
    internal sealed class ModConfig
    {
        public bool Enabled { get; set; } = true;
        /// <summary>0 Gentle, 1 Normal, 2 Harsh.</summary>
        public int Difficulty { get; set; } = 1;
        public bool Hunger { get; set; } = true;
        public bool Thirst { get; set; } = true;
        public bool Sanity { get; set; } = true;
        /// <summary>Monsters rise from the ground and watch; the light fails.</summary>
        public bool Hallucinations { get; set; } = true;
        /// <summary>At 30% sanity or less, monsters hunt you.</summary>
        public bool ShadowAttacks { get; set; } = true;
        /// <summary>Low sanity slows you down, to half speed at 0%.</summary>
        public bool FearSlows { get; set; } = true;
        /// <summary>Warnings, voices and taunts in the chat.</summary>
        public bool Messages { get; set; } = true;
        /// <summary>The low dread sound under the music at low sanity.</summary>
        public bool Music { get; set; } = true;
        /// <summary>Company, talking, pets and animals restore sanity.</summary>
        public bool Comfort { get; set; } = true;
        public bool VillagerReactions { get; set; } = true;
        public bool StartWithBottle { get; set; } = true;
        /// <summary>Show what a food or drink restores when you hover it.</summary>
        public bool FoodTips { get; set; } = true;

        public float Rate => this.Difficulty switch { 0 => 0.65f, 2 => 1.4f, _ => 1f };
    }
}
