$(function () {
    var $form = $('#order-form');
    var $search = $('#product-search');
    var $results = $('#product-results');
    var $lines = $('#order-lines tbody');
    var timer;
    var requestId = 0;

    // MVC's model binder needs consecutive indexes.
    function reindex() {
        $lines.find('tr').each(function (index) {
            $(this).find('[data-field]').each(function () {
                this.name = 'Lines[' + index + '].' + $(this).data('field');
            });
        });
    }

    function field(type, name, value) {
        return $('<input>').attr({ type: type, 'data-field': name }).val(value);
    }

    function addLine(product) {
        var $existing = $lines.find('[data-field=ProductId]').filter(function () {
            return this.value === String(product.id);
        });
        if ($existing.length) {
            $existing.closest('tr').find('[data-field=Quantity]').focus();
            return;
        }

        var $quantity = field('number', 'Quantity', 1)
            .attr({ min: 1, max: 10000, required: true, 'aria-label': 'Quantity' })
            .addClass('form-control');
        $('<tr>').append(
            $('<td>').text(product.name).append(
                field('hidden', 'ProductId', product.id),
                field('hidden', 'ProductName', product.name)),
            $('<td>').append($quantity),
            $('<td class="text-right">').append('<button type="button" class="btn btn-link remove-line">Remove</button>')
        ).appendTo($lines);
        reindex();
        $quantity.focus().select();
    }

    function showResults(products) {
        $results.empty();
        if (!products.length) {
            $results.append('<div class="list-group-item text-muted">No products found.</div>');
        }
        $.each(products, function (_, product) {
            $('<button type="button" class="list-group-item">')
                .text(product.name + ' (' + product.sku + '), ' + product.price.toFixed(2) + ', stock: ' + product.stock)
                .on('click', function () {
                    $results.empty();
                    $search.val('');
                    addLine(product);
                })
                .appendTo($results);
        });
    }

    $search.on('input', function () {
        clearTimeout(timer);
        var term = $.trim($search.val());
        var current = ++requestId;
        if (term.length < 2) {
            $results.empty();
            return;
        }
        timer = setTimeout(function () {
            $.getJSON($form.data('lookup-url'), { term: term })
                .done(function (products) {
                    if (current === requestId) {
                        showResults(products);
                    }
                })
                .fail(function () {
                    if (current === requestId) {
                        $results.html('<div class="list-group-item text-danger">Search failed. Try again.</div>');
                    }
                });
        }, 250);
    });

    $search.on('keydown', function (e) {
        if (e.which === 13) {
            e.preventDefault();
        }
    });

    $lines.on('click', '.remove-line', function () {
        $(this).closest('tr').remove();
        reindex();
    });
});
