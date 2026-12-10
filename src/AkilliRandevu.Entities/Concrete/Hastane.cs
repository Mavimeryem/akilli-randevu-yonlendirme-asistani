using AkilliRandevu.Entities.Common;

namespace AkilliRandevu.Entities.Concrete;

/// <summary>
/// Doktorların çalıştığı hastane/poliklinik ve bulunduğu il. Hastane 1-N Doktor.
/// İl doktorda değil burada tutulur (3NF): il, doktora değil çalıştığı hastaneye bağlıdır.
/// </summary>
public class Hastane : BaseEntity
{
    public string Ad { get; set; } = null!;
    public string Il { get; set; } = null!;

    public ICollection<Doktor> Doktorlar { get; set; } = new List<Doktor>();
}
