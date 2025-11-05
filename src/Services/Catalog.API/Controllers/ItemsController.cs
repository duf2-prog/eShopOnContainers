using Catalog.API.Data;
using Catalog.API.Integration.ItemEvents;
using Catalog.API.Model;
using Catalog.API.Model.CatalogItemDTO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace Catalog.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ItemsController : ControllerBase
    {
        private readonly CatalogContext _context;
        private readonly IEventsPublisher _eventsPublisher;

        public ItemsController(CatalogContext context, IEventsPublisher eventsPublisher)
        {
            _context = context;
            _eventsPublisher = eventsPublisher;
        }

        // GET: api/Items
        [HttpGet]
        [ProducesResponseType(typeof(PaginatedItemsDTO<CatalogItemDTO>), (int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> GetCatalogItems([FromQuery] int pageSize = 10, [FromQuery] int pageIndex = 0)
        {
            var itetmsOnPage = await _context.CatalogItems
                .Include(item => item.CatalogBrand).Include(item => item.CatalogType)
                .Select(item => new CatalogItemDTO()
                {
                    Name = item.Name,
                    Description = item.Description,
                    Price = item.Price,
                    CatalogType = item.CatalogType.Type,
                    CatalogBrand = item.CatalogBrand.Brand,
                    AvailableStock = item.AvailableStock,
                    RestockThreshold = item.RestockThreshold,
                    MaxStockThreshold = item.MaxStockThreshold,
                    OnReorder = item.OnReorder
                }).OrderBy(c => c.Name)
                    .Skip(pageSize * pageIndex)
                    .Take(pageSize)
                    .ToListAsync();

            var totalItems = await _context.CatalogItems.LongCountAsync();
            var model = new PaginatedItemsDTO<CatalogItemDTO>(pageIndex, pageSize, totalItems, itetmsOnPage);
            return Ok(model);
        }

        // GET: api/Items/5
        [HttpGet("{id}")]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        [ProducesResponseType(typeof(CatalogItemDTO), (int)HttpStatusCode.OK)]
        public async Task<ActionResult<CatalogItem>> GetCatalogItem(int id)
        {
            if (id <= 0)
                return BadRequest();
            var catalogItem = await _context.CatalogItems
                .Include(item => item.CatalogBrand).Include(item => item.CatalogType)
                .FirstOrDefaultAsync<CatalogItem>(item => item.Id == id);

            if (catalogItem == null)
            {
                return NotFound();
            }

            var catalogItemDTO = new CatalogItemDTO()
            {
                Name = catalogItem.Name,
                Description = catalogItem.Description,
                Price = catalogItem.Price,
                CatalogType = catalogItem.CatalogType.Type,
                CatalogBrand = catalogItem.CatalogBrand.Brand,
                AvailableStock = catalogItem.AvailableStock,
                RestockThreshold = catalogItem.RestockThreshold,
                MaxStockThreshold = catalogItem.MaxStockThreshold,
                OnReorder = catalogItem.OnReorder
            };

            return catalogItem;
        }

        [HttpPut]
        [ProducesResponseType(typeof(CatalogItemDTO), (int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<ActionResult<CatalogItemDTO>> PutCatalogItem(CatalogItemDTO itemDTO)
        {
            bool priceChanged = false;

            if (itemDTO.Name == null) return BadRequest();

            CatalogItem item = await _context.CatalogItems.Include(i => i.CatalogBrand).Include(i => i.CatalogType)
                .FirstOrDefaultAsync(i => i.Name == itemDTO.Name);

            if (item == null) return NotFound($"Item {itemDTO.Name} does not exist in the catalog");
            if (item.Price != itemDTO.Price) priceChanged = true;
            if (item.CatalogType.Type != itemDTO.CatalogType)
            {
                var type = _context.CatalogTypes.FirstOrDefault(t => t.Type == itemDTO.CatalogType);
                if (type != null) item.CatalogType = new CatalogType { Type = itemDTO.CatalogType };
                else item.CatalogType = type;
            }
            if (item.CatalogBrand.Brand != itemDTO.CatalogBrand)
            {
                var brand = _context.CatalogBrands.FirstOrDefault(b => b.Brand == itemDTO.CatalogBrand);
                if (brand != null) item.CatalogBrand = new CatalogBrand { Brand = itemDTO.CatalogBrand };
                else item.CatalogBrand = brand;
            }

            item.MaxStockThreshold = itemDTO.MaxStockThreshold;
            item.Name = itemDTO.Name;
            item.OnReorder = itemDTO.OnReorder;
            item.Price = itemDTO.Price;
            item.RestockThreshold = itemDTO.RestockThreshold;
            item.AvailableStock = itemDTO.AvailableStock;
            item.Description = itemDTO.Description;
            _context.Entry(item).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            try
            {
                await _context.SaveChangesAsync();
                if (priceChanged)
                {
                    var itemPriceChangedEvent = new ItemPriceChangedEvent
                    {
                        Name = item.Name,
                        Price = item.Price
                    };
                    await _eventsPublisher.Publish(itemPriceChangedEvent);

                }
            }
            catch (DbUpdateConcurrencyException)
            {
                throw;
            }

            return Ok(itemDTO);
        }

        // PUT: api/Items/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutCatalogItem(int id, CatalogItem catalogItem)
        {
            if (id != catalogItem.Id)
            {
                return BadRequest();
            }

            _context.Entry(catalogItem).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!CatalogItemExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            return NoContent();
        }

        // POST: api/Items
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        [ProducesResponseType((int)HttpStatusCode.Created)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        public async Task<ActionResult<CatalogItemDTO>> PostCatalogItem(CatalogItemDTO catalogItemDTO)
        {
            CatalogItem catalogItem = await _context.CatalogItems.FirstOrDefaultAsync(ci => ci.Name == catalogItemDTO.Name);

            if (catalogItem != null) return BadRequest("Product Name must be unique");

            catalogItem = new CatalogItem()
            {
                Name = catalogItem.Name,
                Description = catalogItem.Description,
                Price = catalogItem.Price,
                AvailableStock = catalogItem.AvailableStock,
                RestockThreshold = catalogItem.RestockThreshold,
                MaxStockThreshold = catalogItem.MaxStockThreshold,
                OnReorder = catalogItem.OnReorder,
            };

            CatalogType catalogType = await _context.CatalogTypes.FirstOrDefaultAsync(ct => ct.Type == catalogItemDTO.CatalogType);
            if (catalogType == null) catalogType = new CatalogType() { Type = catalogItemDTO.CatalogType };

            CatalogBrand catalogBrand = await _context.CatalogBrands.FirstOrDefaultAsync(cb => cb.Brand == catalogItemDTO.CatalogBrand);
            if (catalogBrand == null) catalogBrand = new CatalogBrand() { Brand = catalogItemDTO.CatalogBrand };

            catalogItem.CatalogBrand = catalogBrand;
            catalogItem.CatalogType = catalogType;
            _context.CatalogItems.Add(catalogItem);
            await _context.SaveChangesAsync();
            return CreatedAtAction("GetCatalogItem", new { id = catalogItem.Id }, catalogItemDTO);
        }

        // DELETE: api/Items/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCatalogItem(int id)
        {
            var catalogItem = await _context.CatalogItems.FindAsync(id);
            if (catalogItem == null)
            {
                return NotFound();
            }

            _context.CatalogItems.Remove(catalogItem);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool CatalogItemExists(int id)
        {
            return _context.CatalogItems.Any(e => e.Id == id);
        }
    }
}
