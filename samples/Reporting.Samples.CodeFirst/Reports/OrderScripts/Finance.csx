public decimal LineGross(int ordered, decimal unitPrice)
    => Math.Round(ordered * unitPrice, 2, MidpointRounding.ToEven);

public decimal DiscountShare(decimal grossBefore, decimal lineGross, decimal orderGross, decimal discount)
{
    if (orderGross == 0m && discount == 0m) return 0m;
    if (orderGross <= 0m || discount < 0m || discount > orderGross ||
        grossBefore < 0m || lineGross < 0m || grossBefore + lineGross > orderGross)
    {
        throw new ArgumentOutOfRangeException(nameof(orderGross), "Invalid order allocation basis.");
    }

    decimal DiscountThrough(decimal gross)
        => Math.Round(discount * gross / orderGross, 2, MidpointRounding.ToEven);

    // Adjacent lines share an endpoint. Their rounded differences add up to the exact order discount.
    return DiscountThrough(grossBefore + lineGross) - DiscountThrough(grossBefore);
}

public decimal LineNet(decimal lineGross, decimal allocatedDiscount) => lineGross - allocatedDiscount;
