'use strict';

const itemTests = require('./itemTests');
const stockTests = require('./stockTests');
const priceCalculatorTests = require('./priceCalculatorTests');
const textUtilTests = require('./textUtilTests');

/**
 * Every test that runs, in run order. A test function that is not listed here never runs.
 * @returns {Array<{name: string, body: Function}>} The registered tests.
 */
function all() {
  return [
    { name: 'itemConstructorSetsValues', body: itemTests.itemConstructorSetsValues },
    { name: 'itemConstructorNegativePriceThrows', body: itemTests.itemConstructorNegativePriceThrows },
    { name: 'stockAddSameSkuMergesQuantity', body: stockTests.stockAddSameSkuMergesQuantity },
    { name: 'stockRemoveReducesQuantity', body: stockTests.stockRemoveReducesQuantity },
    { name: 'stockRemoveUnknownSkuThrows', body: stockTests.stockRemoveUnknownSkuThrows },
    { name: 'truncateNullThrows', body: textUtilTests.truncateNullThrows },
    { name: 'truncateTooSmallThrows', body: textUtilTests.truncateTooSmallThrows },
    { name: 'truncateExactLengthIsKept', body: textUtilTests.truncateExactLengthIsKept },
    { name: 'truncateLongIsCut', body: textUtilTests.truncateLongIsCut },
    { name: 'priceCalculatorLineTotalMultiplies', body: priceCalculatorTests.priceCalculatorLineTotalMultiplies }
  ];
}

module.exports = { all };
