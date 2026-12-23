using System;

namespace Zeldexile.Domain
{
    /// <summary>What a face shows.</summary>
    public enum Mood
    {
        Calm, Warm, Joy, Laugh, Sad, Worry, Fear, Surprise, Think, Stern, Strain
    }

    /// <summary>
    /// Reads the mood of a line sentence by sentence, so that a joke that ends badly is told with two faces. It only looks
    /// for the words the people of the valley really use (Dialogue, Quests, Story), in the line as it is said to the hero
    /// (<see cref="Heroes.Fit(string)"/>): a warm word is warm in both its forms.
    /// </summary>
    public static class Tone
    {
        private static readonly (Mood mood, string[] words)[] Signs =
        {
            (Mood.Laugh, new[] { "ha ha", "brincadeira", "mentira", "piada", "coragem." }),
            (Mood.Surprise, new[] { "ué", "olha só", "é você!", "que engraçado" }),
            (Mood.Sad, new[]
            {
                "triste", "saudade", "eu perco", "levou", "perdoa", "desculpa", "morre", "morreu", "não brota", "não nasce", "coitada", "me esperando", "nenhum voltou",
                "não fecha", "faltando um", "esquec", "lá embaixo", "é só repetição", "nunca acaba", "nunca parei", "eu parei", "somos dois", "sumiu", "nunca mais"
            }),
            (Mood.Stern, new[] { "não pisa", "não sacode", "não conta", "pela beirada", "arma eu não vendo", "não morde", "fala baixo" }),
            (Mood.Worry, new[]
            {
                "lua vermelha", "lua de sangue", "enche de sangue", "goblin", "dá medo", "ronco", "quebr", "cuidado", "desabou", "criatura", "fogo no morro", "não aguenta",
                "atrasada", "faltam", "monstro", "sozinhos"
            }),
            (Mood.Think, new[] { "…", "hum", "acho", "dizem", "estranho", "engraçado", "esquisita", "não me lembro", "quer dizer", "talvez", "se pensar" }),
            (Mood.Warm, new[] { "bom dia", "boa tarde", "boa noite", "boas noites", "meu filho", "minha filha", "meu bem", "flor", "obrigad", "bem-vindo", "bem-vinda", "vai em paz", "vai com", "de graça", "meu amigo", "minha amiga" })
        };

        /// <summary>Where the sentence that holds this letter begins.</summary>
        public static int SentenceAt(string line, int letter)
        {
            var start = 0;
            var last = Math.Min(letter, line.Length - 1);
            for (var i = 1; i < last; i++)
                if (line[i] == ' ' && (line[i - 1] == '.' || line[i - 1] == '!' || line[i - 1] == '?' || line[i - 1] == '”' && i > 1 && ".!?".IndexOf(line[i - 2]) >= 0)) start = i + 1;
            return start;
        }

        /// <summary>The sentence that begins here.</summary>
        public static string Sentence(string line, int start)
        {
            for (var i = start; i < line.Length; i++)
                if ((line[i] == '.' || line[i] == '!' || line[i] == '?') && (i + 1 >= line.Length || line[i + 1] == ' ' || line[i + 1] == '”')) return line.Substring(start, i + 1 - start);
            return line.Substring(start);
        }

        public static Mood Of(string sentence)
        {
            if (string.IsNullOrWhiteSpace(sentence)) return Mood.Calm;
            var low = sentence.ToLowerInvariant();
            foreach (var (mood, words) in Signs)
                foreach (var word in words)
                {
                    var at = low.IndexOf(word, StringComparison.Ordinal);
                    // Whole beginnings of words: "ué" is not in "quem é".
                    if (at < 0 || at > 0 && char.IsLetter(low[at - 1]) && char.IsLetter(word[0])) continue;
                    // Something shouted with a smile is not a warning.
                    if (mood == Mood.Warm && sentence.EndsWith("!")) return Mood.Joy;
                    return mood;
                }
            if (sentence.EndsWith("!")) return Mood.Joy;
            return sentence.EndsWith("?") ? Mood.Think : Mood.Calm;
        }
    }
}
