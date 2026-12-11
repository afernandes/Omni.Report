---@param ordered integer
---@param available integer
---@return string
function ShippingStatus(ordered, available)
    if available >= ordered then return "Ready" end
    if available > 0 then return "Partial" end
    return "Backorder"
end

---@param unitPrice number
---@return string
function PriceCategory(unitPrice)
    if unitPrice == 0 then return "Complimentary" end
    return "Standard"
end

---@param formattedPrice string
---@return string
function PriceLabel(formattedPrice)
    return "Unit price " .. formattedPrice
end

---@param formattedNet string
---@return string
function PayableLabel(formattedNet)
    return "Payable " .. formattedNet
end
